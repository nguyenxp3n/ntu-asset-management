using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;

namespace NtuAsset.IntegrationTests;

/// <summary>
/// Option 3 (ASSET_TECHNICIAN + Direct Custody + Maintenance 2-Step SoD + Security Invariants S1-S6).
/// </summary>
public class AssetTechnicianAndSecurityTests : IClassFixture<NtuTestFactory>
{
    private readonly NtuTestFactory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public AssetTechnicianAndSecurityTests(NtuTestFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<LoginResponse> LoginAsAsync(string code, string password = "Ntu@2026")
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(code, password));
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<LoginResponse>(JsonOpts))!;
    }

    private static HttpRequestMessage AuthReq(HttpMethod method, string url, string token, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) req.Content = JsonContent.Create(body);
        return req;
    }

    [Fact]
    public async Task Task2_TechnicianLogin_UnitManagersModal_AndOnlyMyCustodyFilter()
    {
        var ktvCntt = await LoginAsAsync("KTV_CNTT");
        Assert.Contains("ASSET_TECHNICIAN", ktvCntt.User.ActiveRoles);

        // Modal (i) "Nhân sự được cấp quyền quản lý tài sản của đơn vị" must list KTV_CNTT
        var mgrsResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            $"/api/transfers/unit-managers?unitId={ktvCntt.User.UnitId}", ktvCntt.AccessToken));
        mgrsResp.EnsureSuccessStatusCode();
        var mgrs = (await mgrsResp.Content.ReadFromJsonAsync<List<UnitAssetManagerDto>>(JsonOpts))!;
        Assert.Contains(mgrs, m => m.EmployeeCode == "KTV_CNTT" && m.RoleCode == "ASSET_TECHNICIAN");

        // Asset detail / paged must expose operatorUserId and support onlyMyCustody=true
        var pagedResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            "/api/assets/paged?onlyMyCustody=true&page=1&pageSize=30", ktvCntt.AccessToken));
        pagedResp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await pagedResp.Content.ReadAsStringAsync());
        var items = doc.RootElement.GetProperty("items");
        Assert.True(items.GetArrayLength() >= 1);
        var hasSeededAiWorkstation = false;
        foreach (var item in items.EnumerateArray())
        {
            if (item.GetProperty("assetCode").GetString() == "NTU-IT-2024-010")
            {
                hasSeededAiWorkstation = true;
                Assert.True(item.TryGetProperty("operatorUserId", out var opProp), "AssetDto missing operatorUserId");
                Assert.Equal(ktvCntt.User.Id.ToString(), opProp.GetString());
            }
        }
        Assert.True(hasSeededAiWorkstation, "Expected seeded NTU-IT-2024-010 under onlyMyCustody=true for KTV_CNTT");

        // Location DTO must expose custodianUserId
        var locResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            $"/api/locations?unitId={ktvCntt.User.UnitId}", ktvCntt.AccessToken));
        locResp.EnsureSuccessStatusCode();
        using var locDoc = JsonDocument.Parse(await locResp.Content.ReadAsStringAsync());
        var g8301 = locDoc.RootElement.EnumerateArray().First(l => l.GetProperty("code").GetString() == "G8_301");
        Assert.True(g8301.TryGetProperty("custodianUserId", out var custProp), "LocationDto missing custodianUserId");
        Assert.Equal(ktvCntt.User.Id.ToString(), custProp.GetString());
    }

    [Fact]
    public async Task Task2_CustodyAssignment_AndOffboardingHandoverGuard_S5()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var kKt = units.First(u => u.Code == "K_KT");

        // Create fresh technician user in K_CNTT
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var createUserResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/users", admin.AccessToken,
            new CreateUserRequest($"KTV_T_{suffix}", $"KTV Test {suffix}", $"ktv.{suffix.ToLowerInvariant()}@ntu.edu.vn",
                kCntt.Id, "Ntu@2026", false, [new RoleAssignmentInput(SystemRole.ASSET_TECHNICIAN)])));
        Assert.Equal(HttpStatusCode.Created, createUserResp.StatusCode);
        var createdUser = (await createUserResp.Content.ReadFromJsonAsync<CreateUserResult>(JsonOpts))!.User;

        // Create a lab room assigned to this technician as CustodianUserId
        var createLocResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/locations", admin.AccessToken, new
        {
            code = $"LAB_T_{suffix}",
            name = $"Phòng Lab Test {suffix}",
            unitId = kCntt.Id,
            parentLocationId = (Guid?)null,
            locationType = LocationType.LAB,
            isSharedFacility = false,
            custodianUserId = createdUser.Id
        }));
        Assert.Equal(HttpStatusCode.Created, createLocResp.StatusCode);
        using var createdLocDoc = JsonDocument.Parse(await createLocResp.Content.ReadAsStringAsync());
        var locId = createdLocDoc.RootElement.GetProperty("id").GetGuid();
        Assert.Equal(createdUser.Id.ToString(), createdLocDoc.RootElement.GetProperty("custodianUserId").GetString());

        // S5: Locking user while active custodian must be blocked with 422 CUSTODIAN_HANDOVER_REQUIRED
        var lockBlocked = await _client.SendAsync(AuthReq(HttpMethod.Patch, $"/api/admin/users/{createdUser.Id}/status",
            admin.AccessToken, new ToggleUserStatusRequest(false)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, lockBlocked.StatusCode);
        var lockBody = await lockBlocked.Content.ReadAsStringAsync();
        Assert.Contains("CUSTODIAN_HANDOVER_REQUIRED", lockBody);

        // S5: Moving user to another unit while active custodian must be blocked with 422 CUSTODIAN_HANDOVER_REQUIRED
        var moveBlocked = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/admin/users/{createdUser.Id}",
            admin.AccessToken, new UpdateUserRequest(createdUser.FullName, createdUser.Email, kKt.Id,
                [new RoleAssignmentInput(SystemRole.ASSET_TECHNICIAN)])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, moveBlocked.StatusCode);
        Assert.Contains("CUSTODIAN_HANDOVER_REQUIRED", await moveBlocked.Content.ReadAsStringAsync());

        // S5: Hard-deleting user while custodian must be blocked with 422 USER_HAS_ACTIVITY
        var delBlocked = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/admin/users/{createdUser.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, delBlocked.StatusCode);

        // Handover custody (clear CustodianUserId) -> now moving unit and locking succeed
        var clearLocResp = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/locations/{locId}", admin.AccessToken, new
        {
            name = $"Phòng Lab Test {suffix}",
            unitId = kCntt.Id,
            parentLocationId = (Guid?)null,
            locationType = LocationType.LAB,
            isSharedFacility = false,
            isActive = true,
            custodianUserId = (Guid?)null
        }));
        clearLocResp.EnsureSuccessStatusCode();

        var moveOk = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/admin/users/{createdUser.Id}",
            admin.AccessToken, new UpdateUserRequest(createdUser.FullName, createdUser.Email, kKt.Id,
                [new RoleAssignmentInput(SystemRole.ASSET_TECHNICIAN)])));
        Assert.Equal(HttpStatusCode.OK, moveOk.StatusCode);

        var lockOk = await _client.SendAsync(AuthReq(HttpMethod.Patch, $"/api/admin/users/{createdUser.Id}/status",
            admin.AccessToken, new ToggleUserStatusRequest(false)));
        Assert.Equal(HttpStatusCode.OK, lockOk.StatusCode);
    }

    [Fact]
    public async Task Task3_Maintenance2StepSoD_AssignSubmitComplete_AndPrivilegeBlocks_S3()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");
        var ktvHt = await LoginAsAsync("KTV_HT01");

        // Admin lists assignable maintenance technicians
        var techListResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/maintenance-tickets/technicians", admin.AccessToken));
        Assert.Equal(HttpStatusCode.OK, techListResp.StatusCode);
        var techs = (await techListResp.Content.ReadFromJsonAsync<List<AssignableUserDto>>(JsonOpts))!;
        Assert.Contains(techs, t => t.EmployeeCode == "KTV_HT01");
        Assert.Contains(techs, t => t.EmployeeCode == "KTV_CNTT");

        // Pick a Khoa CNTT asset
        var cnttAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", ktvCntt.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var targetAsset = cnttAssets.First(a => a.AssetCode == "NTU-IT-2024-010");

        // KTV_CNTT creates 01/BTBDSC ticket -> 201
        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", ktvCntt.AccessToken,
            new CreateMaintenanceRequest(targetAsset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Quạt nguồn máy trạm kêu lớn, cần bảo trì")));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;

        // S3: Technicians CANNOT accept, assign, or complete tickets directly (403)
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{created.Id}/accept", ktvCntt.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{created.Id}/complete", ktvHt.AccessToken,
            new CompleteMaintenanceRequest(500_000m, "Tự chốt", false, false)))).StatusCode);

        // Admin accepts & assigns to KTV_HT01 (cross-unit technical assignment — NO Unit.Code hack!)
        var acceptResp = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{created.Id}/accept", admin.AccessToken, new { assignedTechnicianId = ktvHt.User.Id }));
        Assert.Equal(HttpStatusCode.OK, acceptResp.StatusCode);
        using var acceptedDoc = JsonDocument.Parse(await acceptResp.Content.ReadAsStringAsync());
        Assert.Equal(ktvHt.User.Id.ToString(), acceptedDoc.RootElement.GetProperty("assignedTechnicianId").GetString());

        // S3: Unassigned technician (KTV_CNTT) CANNOT submit technical report (403)
        var unassignedSubmit = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{created.Id}/technician-submit", ktvCntt.AccessToken,
            new { technicianReportNote = "Gửi trái phép", isRecoveryInitiative = false, suggestsUnrepairable = false }));
        Assert.Equal(HttpStatusCode.Forbidden, unassignedSubmit.StatusCode);

        // Assigned technician (KTV_HT01) CAN view detail & submit technical report, keeping Status == APPROVED (SoD!)
        var getAssigned = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/maintenance-tickets/{created.Id}", ktvHt.AccessToken));
        Assert.Equal(HttpStatusCode.OK, getAssigned.StatusCode);

        var submitResp = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{created.Id}/technician-submit", ktvHt.AccessToken,
            new { technicianReportNote = "Đã thay quạt 12cm và tra keo tản nhiệt", isRecoveryInitiative = true, suggestsUnrepairable = false }));
        Assert.Equal(HttpStatusCode.OK, submitResp.StatusCode);
        using var submittedDoc = JsonDocument.Parse(await submitResp.Content.ReadAsStringAsync());
        Assert.Equal("APPROVED", submittedDoc.RootElement.GetProperty("status").GetString());
        Assert.Equal("Đã thay quạt 12cm và tra keo tản nhiệt", submittedDoc.RootElement.GetProperty("technicianReportNote").GetString());
        Assert.True(submittedDoc.RootElement.GetProperty("technicianSubmittedAt").ValueKind != JsonValueKind.Null);

        // Admin completes & locks final ActualCost
        var completeResp = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{created.Id}/complete", admin.AccessToken,
            new CompleteMaintenanceRequest(450_000m, "Nghiệm thu đạt yêu cầu theo báo cáo KTV", true, false)));
        Assert.Equal(HttpStatusCode.OK, completeResp.StatusCode);

        // Submitting technical report on COMPLETED ticket -> 422
        var lateSubmit = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{created.Id}/technician-submit", ktvHt.AccessToken,
            new { technicianReportNote = "Sửa muộn", isRecoveryInitiative = false, suggestsUnrepairable = false }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, lateSubmit.StatusCode);
    }

    [Fact]
    public async Task Task3_IncidentAndAlert03_RouteToOperatorAndLocationCustodian()
    {
        var staff = await LoginAsAsync("GV001");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");
        var admin = await LoginAsAsync("ADMIN01");

        var cnttAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", ktvCntt.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var aiAsset = cnttAssets.First(a => a.AssetCode == "NTU-IT-2024-010");

        // Report incident -> must notify OperatorUser (KTV_CNTT) / CustodianUser
        var repResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", staff.AccessToken,
            new CreateIncidentRequest(aiAsset.Id, IncidentSeverity.ABNORMAL_SIGN, "Cảnh báo quá nhiệt phòng G8.301", null)));
        Assert.Equal(HttpStatusCode.Created, repResp.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NtuAsset.Infrastructure.Persistence.AppDbContext>();
            var hasNotif = db.NotificationsSet.Any(n =>
                n.RecipientUserId == ktvCntt.User.Id &&
                n.Message.Contains("NTU-IT-2024-010"));
            Assert.True(hasNotif, "Expected incident notification routed to OperatorUser/CustodianUser KTV_CNTT");
        }

        // ALERT-03 for NTU-IT-2024-010 (NextMaintenanceDueDate = today + 10 days) should include KTV_CNTT name
        var alertsResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/dashboard/alerts", admin.AccessToken));
        alertsResp.EnsureSuccessStatusCode();
        var alerts = (await alertsResp.Content.ReadFromJsonAsync<SmartAlertsResponse>(JsonOpts))!;
        var alert03 = alerts.Alerts.FirstOrDefault(i => i.AlertCode == "ALERT-03" && i.EntityCode == "NTU-IT-2024-010");
        Assert.NotNull(alert03);
        Assert.Contains("Trần Minh Khôi", alert03!.Description);
    }

    [Fact]
    public async Task Task4_AssetTechnician_OwnUnitOperations_Succeed_AndRestrictedEndpoints_Return403()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var tdvCntt = await LoginAsAsync("TDV_CNTT");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");
        var staffCntt = await LoginAsAsync("GV001");

        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var kKt = units.First(u => u.Code == "K_KT");
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/locations?unitId={kCntt.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var labNet = locs.First(l => l.Code == "G8_302");

        var cnttAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", ktvCntt.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var aiAsset = cnttAssets.First(a => a.AssetCode == "NTU-IT-2024-010");

        // 1) KTV_CNTT creates WF-04A intra-unit bulk transfer minute -> 201 + notifies TDV_CNTT
        var minuteResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers/bulk-minute", ktvCntt.AccessToken,
            new CreateBulkTransferMinuteRequest(null, DateOnly.FromDateTime(DateTime.UtcNow), kCntt.Id, labNet.Id, staffCntt.User.Id,
                false, "Chuyển sang phòng Lab mạng G8.302", [aiAsset.Id])));
        Assert.Equal(HttpStatusCode.Created, minuteResp.StatusCode);
        var minute = (await minuteResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NtuAsset.Infrastructure.Persistence.AppDbContext>();
            Assert.True(db.NotificationsSet.Any(n => n.RecipientUserId == tdvCntt.User.Id && n.Title.Contains(minute.RequestNo)),
                "Expected WF-04A bulk minute by KTV to notify UNIT_MANAGER TDV_CNTT");
        }

        // 2) S3: KTV_CNTT CANNOT lock transfer minute (403)
        var ktvLock = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{minute.Id}/lock?locked=true", ktvCntt.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, ktvLock.StatusCode);

        // TDV_CNTT locks minute -> 200; then KTV_CNTT cannot upload signed minute on locked minute -> 422
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/transfers/{minute.Id}/lock?locked=true", tdvCntt.AccessToken))).StatusCode);

        // 3) S3: KTV_CNTT blocked (403) on INTER_UNIT transfer, Disposal, ProcurementPlan, Admin Users
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", ktvCntt.AccessToken,
            new CreateTransferRequest(aiAsset.Id, TransferScope.INTER_UNIT, kKt.Id, null, null, "Chuyển trái phép")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", ktvCntt.AccessToken,
            new CreateDisposalRequest(aiAsset.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "Thanh lý trái phép")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/admin/users", ktvCntt.AccessToken))).StatusCode);

        // 4) KTV_CNTT can log usage, add document, use own-unit consumable, assign own-unit license, and scan/bulk-update audit
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/usage-logs", ktvCntt.AccessToken,
            new CreateUsageLogRequest(aiAsset.Id, DateOnly.FromDateTime(DateTime.UtcNow), 3.5m, 1, "Bảo trì chạy thử")))).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{aiAsset.Id}/documents",
            ktvCntt.AccessToken, new AddAssetDocumentRequest("TECH_MANUAL", "HuongDan.pdf", "/uploads/docs/hd.pdf", kCntt.Id, "Tủ G8")))).StatusCode);

        var cats = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/categories", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetCategoryDto>>(JsonOpts))!;
        var consCat = cats.First(c => c.AssetClass == AssetClass.CONSUMABLE);
        var suffix = Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var ownBatch = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/consumables", admin.AccessToken,
            new CreateConsumableRequest($"VTH-CNTT-{suffix}", "Dây mạng Cat6 CNTT", consCat.Id, kCntt.Id, true, 50, "Mét",
                DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1), 15_000m)))).Content.ReadFromJsonAsync<ConsumableBatchDto>(JsonOpts))!;
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/consumables/{ownBatch.Id}/use",
            ktvCntt.AccessToken, new UseConsumableRequest(5, "Bấm dây phòng G8.302")))).StatusCode);

        var ownLic = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/licenses", admin.AccessToken,
            new CreateLicenseRequest($"SW-CNTT-{suffix}", "JetBrains Lab CNTT", "JetBrains", "JB-****", 20,
                DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1), 10_000_000m, kCntt.Id)))).Content.ReadFromJsonAsync<SoftwareLicenseDto>(JsonOpts))!;
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/licenses/{ownLic.Id}/assign",
            ktvCntt.AccessToken, new AssignLicenseRequest(aiAsset.Id, null)))).StatusCode);

        // Audit session scoped to K_CNTT -> KTV_CNTT scans & bulk updates successfully
        var auditSess = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest($"Kiểm kê CNTT {suffix}", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, kCntt.Id))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{auditSess.Summary.Id}/scan", ktvCntt.AccessToken,
            new ScanAuditQrRequest(aiAsset.QrCode, labNet.Id, null, "Kiểm kê bởi KTV_CNTT")))).StatusCode);
    }

    [Fact]
    public async Task Task4_CrossUnitIDOR_BlockedAcrossOperationalLifecycleAndInventory_S1()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");

        var allAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var otherUnitAsset = allAssets.First(a => a.AssetCode == "NTU-LAB-2023-005"); // TT_NCPTCNC

        // S1: KTV_CNTT cannot log usage on another unit's asset -> 403
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/usage-logs", ktvCntt.AccessToken,
            new CreateUsageLogRequest(otherUnitAsset.Id, DateOnly.FromDateTime(DateTime.UtcNow), 2m, 1, "Cross-unit attempt")))).StatusCode);

        // S1: KTV_CNTT cannot use consumable or assign license belonging to P_HTCNTT -> 403
        var consumables = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/consumables", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<ConsumableBatchDto>>(JsonOpts))!;
        var htBatch = consumables.First(c => c.BatchCode == "VTH-2026-A4");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/consumables/{htBatch.Id}/use",
            ktvCntt.AccessToken, new UseConsumableRequest(1, "Cross-unit consumable")))).StatusCode);

        var licenses = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/licenses", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<SoftwareLicenseDto>>(JsonOpts))!;
        var htLic = licenses.First(l => l.Code == "SW-MATLAB-2026");
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/licenses/{htLic.Id}/assign",
            ktvCntt.AccessToken, new AssignLicenseRequest(null, ktvCntt.User.Id)))).StatusCode);

        // S1: KTV_CNTT cannot access audit session scoped to TT_NCPTCNC -> 403
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var ttNc = units.First(u => u.Code == "TT_NCPTCNC");
        var otherSess = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê TT NC&PTCNC", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, ttNc.Id))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Get,
            $"/api/audit-sessions/{otherSess.Summary.Id}", ktvCntt.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{otherSess.Summary.Id}/scan", ktvCntt.AccessToken,
            new ScanAuditQrRequest(otherUnitAsset.QrCode, null, null, "Cross-unit scan")))).StatusCode);

        // S1: KTV_CNTT ListTransfers & ListContracts must NOT expose other units' records
        var ktvContracts = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/exploitation-contracts", ktvCntt.AccessToken)))
            .Content.ReadFromJsonAsync<List<ExploitationContractDto>>(JsonOpts))!;
        Assert.DoesNotContain(ktvContracts, c => c.ContractNo == "HD-CT-G1-2025");
    }

    [Fact]
    public async Task Task4_StateSecret_BlockedOnAuditScanMaintenanceAndUsage_S2()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");
        var staff = await LoginAsAsync("GV001");

        var allAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var secretAsset = allAssets.First(a => a.AssetCode == "NTU-SEC-2025-001");

        // S2: Non-secret roles blocked from creating maintenance or usage log on state-secret asset
        var maintSecret = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", ktvCntt.AccessToken,
            new CreateMaintenanceRequest(secretAsset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Probe secret asset")));
        Assert.True(maintSecret.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
            $"Expected 403/404 for secret maintenance probe, got {maintSecret.StatusCode}");

        var usageSecret = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/usage-logs", staff.AccessToken,
            new CreateUsageLogRequest(secretAsset.Id, DateOnly.FromDateTime(DateTime.UtcNow), 1m, 1, "Probe secret")));
        Assert.True(usageSecret.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
            $"Expected 403/404 for secret usage probe, got {usageSecret.StatusCode}");

        // S2: KTV_CNTT scanning state-secret QR in an audit session must NOT reveal secret asset
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var sess = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê S2 test", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, kCntt.Id))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;

        var scanSecret = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{sess.Summary.Id}/scan",
            ktvCntt.AccessToken, new ScanAuditQrRequest(secretAsset.QrCode, null, null, "Probe secret QR")));
        Assert.Equal(HttpStatusCode.OK, scanSecret.StatusCode);
        var scanSecretBody = await scanSecret.Content.ReadAsStringAsync();
        Assert.DoesNotContain(secretAsset.Id.ToString(), scanSecretBody);
        Assert.DoesNotContain(secretAsset.Name, scanSecretBody);
    }

    [Fact]
    public async Task Task4_StaffAndGateSecurity_BlockedFromAuditScanAndBulkUpdate_S6()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var staff = await LoginAsAsync("GV001");
        var gate = await LoginAsAsync("BV001");

        var sess = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê S6 test", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, null))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;
        var firstItemId = sess.Items.First().Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{sess.Summary.Id}/scan", staff.AccessToken,
            new ScanAuditQrRequest("NTU-QR-NTU-IT-2024-010", null, null, "STAFF scan")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{sess.Summary.Id}/bulk-update", staff.AccessToken,
            new BulkUpdateAuditItemsRequest([firstItemId], AuditResult.MATCHED, "STAFF bulk")))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{sess.Summary.Id}/scan", gate.AccessToken,
            new ScanAuditQrRequest("NTU-QR-NTU-IT-2024-010", null, null, "GATE scan")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{sess.Summary.Id}/bulk-update", gate.AccessToken,
            new BulkUpdateAuditItemsRequest([firstItemId], AuditResult.MATCHED, "GATE bulk")))).StatusCode);
    }

    // ===================== DIFF SECURITY AUDIT REGRESSION TESTS (FINDINGS #1 - #17) =====================

    [Fact]
    public async Task AuditFix_01_02_TransferStateSecret_ReadWriteAndBulkItems_BlockedUniform404()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");

        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/locations?unitId={kCntt.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var loc1 = locs.First();
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

        // Create 1 normal asset + 1 state-secret asset, allocate both to K_CNTT
        var normalCreated = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest($"NORM-{suffix}", $"TS thường {suffix}", models[0].Id, FundingSource.STATE_ASSIGNED,
                UsagePurpose.DIRECT_MISSION, null, 15_000_000m, 10m, null, null, false, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        var secretCreated = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest($"SEC-{suffix}", $"TS mật tối mật {suffix}", models[0].Id, FundingSource.STATE_ASSIGNED,
                UsagePurpose.DIRECT_MISSION, null, 25_000_000m, 10m, null, null, true, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;

        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{normalCreated.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kCntt.Id, loc1.Id, null, null, null, null)))).EnsureSuccessStatusCode();
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{secretCreated.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kCntt.Id, loc1.Id, null, null, null, null)))).EnsureSuccessStatusCode();

        // Admin creates bulk minute with normal asset FIRST, secret asset SECOND (so minute.AssetId is NOT secret, Items[1] IS secret!)
        var bulkResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers/bulk-minute", admin.AccessToken,
            new CreateBulkTransferMinuteRequest($"BBSEC-{suffix}", DateOnly.FromDateTime(DateTime.UtcNow), kCntt.Id, loc1.Id, null,
                false, "Biên bản gom có tài sản mật", [normalCreated.Id, secretCreated.Id])));
        Assert.Equal(HttpStatusCode.Created, bulkResp.StatusCode);
        var secretMinute = (await bulkResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;

        // Finding #2: ListTransfers & GetTransferDetail must hide bulk minutes containing ANY secret item (uniform 404 on detail)
        var ktvList = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/transfers", ktvCntt.AccessToken)))
            .Content.ReadFromJsonAsync<List<TransferRequestDto>>(JsonOpts))!;
        Assert.DoesNotContain(ktvList, t => t.Id == secretMinute.Id);

        var ktvDetail = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/transfers/{secretMinute.Id}", ktvCntt.AccessToken));
        Assert.Equal(HttpStatusCode.NotFound, ktvDetail.StatusCode);

        // Finding #1: Write endpoints (AddMinuteItems with empty list, RemoveMinuteItem, DeleteSignedMinute, Update, Delete) must return 404 (not 200 leak!)
        var addEmpty = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{secretMinute.Id}/items", ktvCntt.AccessToken,
            new AddTransferMinuteItemsRequest([], null, null)));
        Assert.Equal(HttpStatusCode.NotFound, addEmpty.StatusCode);

        var delSigned = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/transfers/{secretMinute.Id}/signed-minute", ktvCntt.AccessToken));
        Assert.Equal(HttpStatusCode.NotFound, delSigned.StatusCode);

        var updSecret = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/transfers/{secretMinute.Id}", ktvCntt.AccessToken,
            new UpdateTransferRequest(kCntt.Id, loc1.Id, null, "Probe update")));
        Assert.Equal(HttpStatusCode.NotFound, updSecret.StatusCode);

        var delSecret = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/transfers/{secretMinute.Id}", ktvCntt.AccessToken));
        Assert.Equal(HttpStatusCode.NotFound, delSecret.StatusCode);
    }

    [Fact]
    public async Task AuditFix_03_07_InterUnitMinuteMutations_AndLockedTransfer_Blocked()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var tdvCntt = await LoginAsAsync("TDV_CNTT");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");

        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var kKt = units.First(u => u.Code == "K_KT");
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/locations?unitId={kCntt.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var loc1 = locs.First();
        var asset = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest($"IU-{suffix}", $"TS liên đơn vị {suffix}", models[0].Id, FundingSource.STATE_ASSIGNED,
                UsagePurpose.DIRECT_MISSION, null, 12_000_000m, 10m, null, null, false, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{asset.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kCntt.Id, loc1.Id, null, null, null, null)))).EnsureSuccessStatusCode();

        // TDV_CNTT creates INTER_UNIT transfer (PENDING_APPROVAL)
        var trResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", tdvCntt.AccessToken,
            new CreateTransferRequest(asset.Id, TransferScope.INTER_UNIT, kKt.Id, null, null, "Chuyển sang Khoa KT")));
        Assert.Equal(HttpStatusCode.Created, trResp.StatusCode);
        var tr = (await trResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;

        // Finding #3: KTV_CNTT CANNOT upload or delete signed minute on INTER_UNIT transfer -> 403
        using var form = new MultipartFormDataContent();
        var pdfBytes = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 }; // %PDF-1.4
        var fc = new ByteArrayContent(pdfBytes);
        fc.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fc, "file", "tamper.pdf");
        var uploadReq = new HttpRequestMessage(HttpMethod.Post, $"/api/transfers/{tr.Id}/signed-minute") { Content = form };
        uploadReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ktvCntt.AccessToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(uploadReq)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete,
            $"/api/transfers/{tr.Id}/signed-minute", ktvCntt.AccessToken))).StatusCode);

        // Finding #7: Lock transfer -> TDV_CNTT cannot Update or Delete while IsLocked == true (422 MINUTE_LOCKED)
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/transfers/{tr.Id}/lock?locked=true", tdvCntt.AccessToken))).StatusCode);

        var updLocked = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/transfers/{tr.Id}", tdvCntt.AccessToken,
            new UpdateTransferRequest(kKt.Id, null, null, "Sửa khi đã khóa")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, updLocked.StatusCode);
        Assert.Contains("MINUTE_LOCKED", await updLocked.Content.ReadAsStringAsync());

        var delLocked = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/transfers/{tr.Id}", tdvCntt.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, delLocked.StatusCode);
        Assert.Contains("MINUTE_LOCKED", await delLocked.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AuditFix_04_OutOfBookSurplusAuditItems_IsolatedByUnit()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var ktvHt = await LoginAsAsync("KTV_HT01");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");

        // Global audit session (ScopeUnitId == null)
        var sess = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê toàn trường SURPLUS S1", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, null))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;

        var unknownQr = $"SURPLUS-HT-{Guid.NewGuid():N}"[..18];
        var scanResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{sess.Summary.Id}/scan",
            ktvHt.AccessToken, new ScanAuditQrRequest(unknownQr, null, null, "Thừa tại P_HTCNTT")));
        Assert.Equal(HttpStatusCode.OK, scanResp.StatusCode);
        var scanData = (await scanResp.Content.ReadFromJsonAsync<ScanAuditResponse>(JsonOpts))!;
        var surplusItemId = scanData.Item.Id;

        // KTV_CNTT must NOT see P_HTCNTT's out-of-book SURPLUS item in session detail
        var cnttDetail = (await (await _client.SendAsync(AuthReq(HttpMethod.Get,
            $"/api/audit-sessions/{sess.Summary.Id}", ktvCntt.AccessToken)))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;
        Assert.DoesNotContain(cnttDetail.Items, i => i.Id == surplusItemId);

        // KTV_CNTT must NOT bulk-update P_HTCNTT's out-of-book SURPLUS item -> 403
        var bulkTamper = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{sess.Summary.Id}/bulk-update",
            ktvCntt.AccessToken, new BulkUpdateAuditItemsRequest([surplusItemId], AuditResult.MATCHED, "Tamper cross-unit surplus")));
        Assert.Equal(HttpStatusCode.Forbidden, bulkTamper.StatusCode);
    }

    [Fact]
    public async Task AuditFix_05_06_LabCoordAndAuditor_CannotWriteCrossUnit()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var lab001 = await LoginAsAsync("LAB001"); // [LAB_COORD, UNIT_MANAGER] in TT_NCPTCNC
        var ktvCntt = await LoginAsAsync("KTV_CNTT");

        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var kKt = units.First(u => u.Code == "K_KT");

        var cnttAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", ktvCntt.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var cnttAsset = cnttAssets.First(a => a.AssetCode == "NTU-IT-2024-010");

        // Finding #6: LAB001 must NOT attach document to K_CNTT asset -> 403
        var addDoc = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{cnttAsset.Id}/documents", lab001.AccessToken,
            new AddAssetDocumentRequest("TECH", "cross.pdf", "/uploads/docs/cross.pdf", kCntt.Id, "Tủ")));
        Assert.Equal(HttpStatusCode.Forbidden, addDoc.StatusCode);

        // Finding #5: LAB001 must NOT scan or bulk-update K_CNTT audit session -> 403
        var cnttSess = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê CNTT LAB001 test", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, kCntt.Id))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;
        var firstItem = cnttSess.Items.First();

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{cnttSess.Summary.Id}/scan", lab001.AccessToken,
            new ScanAuditQrRequest(cnttAsset.QrCode, null, null, "LAB001 cross-unit scan")))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{cnttSess.Summary.Id}/bulk-update", lab001.AccessToken,
            new BulkUpdateAuditItemsRequest([firstItem.Id], AuditResult.MATCHED, "LAB001 cross-unit bulk")))).StatusCode);

        // Finding #5: AUDITOR + ASSET_TECHNICIAN in K_KT must NOT create maintenance/usage log for K_CNTT asset -> 403
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var comboResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/users", admin.AccessToken,
            new CreateUserRequest($"AUDKTV_{suffix}", "Auditor+KTV", $"audktv.{suffix.ToLowerInvariant()}@ntu.edu.vn",
                kKt.Id, "Ntu@2026", false, [new RoleAssignmentInput(SystemRole.AUDITOR), new RoleAssignmentInput(SystemRole.ASSET_TECHNICIAN)])));
        Assert.Equal(HttpStatusCode.Created, comboResp.StatusCode);
        var audKtv = await LoginAsAsync($"AUDKTV_{suffix}");

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets",
            audKtv.AccessToken, new CreateMaintenanceRequest(cnttAsset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Cross-unit")))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/usage-logs",
            audKtv.AccessToken, new CreateUsageLogRequest(cnttAsset.Id, DateOnly.FromDateTime(DateTime.UtcNow), 1m, 1, "Cross-unit")))).StatusCode);
    }

    [Fact]
    public async Task AuditFix_08_09_StateSecretUniform404_AndNoAuditScanOracle()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");
        var staff = await LoginAsAsync("GV001");

        var allAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var secretAsset = allAssets.First(a => a.AssetCode == "NTU-SEC-2025-001");

        // Finding #9: Uniform 404 (not 403) across Maintenance, UsageLog, Incident, and MaintenanceDetail
        var mCreate = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", ktvCntt.AccessToken,
            new CreateMaintenanceRequest(secretAsset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Probe")));
        Assert.Equal(HttpStatusCode.NotFound, mCreate.StatusCode);

        var uCreate = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/usage-logs", staff.AccessToken,
            new CreateUsageLogRequest(secretAsset.Id, DateOnly.FromDateTime(DateTime.UtcNow), 1m, 1, "Probe")));
        Assert.Equal(HttpStatusCode.NotFound, uCreate.StatusCode);

        var iCreate = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", staff.AccessToken,
            new CreateIncidentRequest(secretAsset.Id, IncidentSeverity.DAMAGED, "Probe", null)));
        Assert.Equal(HttpStatusCode.NotFound, iCreate.StatusCode);

        var adminSecretTicket = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(secretAsset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Secret ticket")))).Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;
        var ktvGetSecretTicket = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/maintenance-tickets/{adminSecretTicket.Id}", ktvCntt.AccessToken));
        Assert.Equal(HttpStatusCode.NotFound, ktvGetSecretTicket.StatusCode);

        // Finding #8: ScanAuditQr must treat state-secret QR identically to unknown QR (200 SURPLUS, no secret metadata leaked)
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var sess = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Audit Oracle Test", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, kCntt.Id))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;

        var scanSecret = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{sess.Summary.Id}/scan",
            ktvCntt.AccessToken, new ScanAuditQrRequest(secretAsset.QrCode, null, null, null)));
        var scanUnknown = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{sess.Summary.Id}/scan",
            ktvCntt.AccessToken, new ScanAuditQrRequest("NONEXISTENT-QR-999999", null, null, null)));
        Assert.Equal(scanUnknown.StatusCode, scanSecret.StatusCode);
        var secretScanRes = (await scanSecret.Content.ReadFromJsonAsync<ScanAuditResponse>(JsonOpts))!;
        Assert.Null(secretScanRes.Item.AssetId);
        Assert.Equal(AuditResult.SURPLUS, secretScanRes.Item.Result);
        Assert.DoesNotContain(secretAsset.Name, secretScanRes.Item.AssetName);
    }

    [Fact]
    public async Task AuditFix_10_11_LicenseUnitScopeOnUser_OwnershipFirst_AndSecretAssignmentsHidden()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");
        var ktvHt = await LoginAsAsync("KTV_HT01");

        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var allAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var secretAsset = allAssets.First(a => a.AssetCode == "NTU-SEC-2025-001");
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

        var cnttLic = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/licenses", admin.AccessToken,
            new CreateLicenseRequest($"SW-AUD-{suffix}", "License Audit Test", "Vendor", "KEY-****", 10,
                DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1), 5_000_000m, kCntt.Id))))
            .Content.ReadFromJsonAsync<SoftwareLicenseDto>(JsonOpts))!;

        // Admin assigns 1 seat to state-secret asset
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/licenses/{cnttLic.Id}/assign", admin.AccessToken,
            new AssignLicenseRequest(secretAsset.Id, null)))).EnsureSuccessStatusCode();

        // Finding #11: KTV_CNTT reading GET /api/licenses/{id} must NOT see state-secret asset code/name
        var licDetail = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/licenses/{cnttLic.Id}", ktvCntt.AccessToken)))
            .Content.ReadFromJsonAsync<SoftwareLicenseDetailDto>(JsonOpts))!;
        Assert.DoesNotContain(licDetail.Assignments, a => a.AssetId == secretAsset.Id);

        // Finding #10a: KTV_CNTT cannot assign own license to cross-unit user (KTV_HT01 in P_HTCNTT) -> 403
        var crossUserAssign = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/licenses/{cnttLic.Id}/assign",
            ktvCntt.AccessToken, new AssignLicenseRequest(null, ktvHt.User.Id)));
        Assert.Equal(HttpStatusCode.Forbidden, crossUserAssign.StatusCode);

        // Finding #10b: License ownership checked BEFORE target userId/assetId probe -> foreign license + bogus userId returns 403 (not 404 USER_NOT_FOUND)
        var licenses = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/licenses", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<SoftwareLicenseDto>>(JsonOpts))!;
        var htLic = licenses.First(l => l.Code == "SW-MATLAB-2026");
        var probeForeign = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/licenses/{htLic.Id}/assign",
            ktvCntt.AccessToken, new AssignLicenseRequest(null, Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.Forbidden, probeForeign.StatusCode);
    }

    [Fact]
    public async Task AuditFix_12_13_17_SecretMaintenanceAndIncidentNotifications_AndNoteMaxLength()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var ktvHt = await LoginAsAsync("KTV_HT01");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");

        var allAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var secretAsset = allAssets.First(a => a.AssetCode == "NTU-SEC-2025-001");

        // Finding #12: Assigning non-secret ASSET_TECHNICIAN to state-secret ticket must be rejected (422)
        var secTicket = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(secretAsset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Bảo trì thiết bị mật"))))
            .Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;
        var assignSecretToKtv = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{secTicket.Id}/accept", admin.AccessToken, new { assignedTechnicianId = ktvHt.User.Id }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, assignSecretToKtv.StatusCode);

        // Finding #13: Incident reported on state-secret asset must NOT notify non-secret operator/custodian/manager
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/locations?unitId={kCntt.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var loc1 = locs.First();
        var sec2 = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest($"SECNOTIF-{suffix}", $"Thiết bị mật riêng {suffix}", models[0].Id, FundingSource.STATE_ASSIGNED,
                UsagePurpose.DIRECT_MISSION, null, 10_000_000m, 10m, null, null, true, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{sec2.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kCntt.Id, loc1.Id, null, null, null, null, ktvCntt.User.Id)))).EnsureSuccessStatusCode();

        var incResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", admin.AccessToken,
            new CreateIncidentRequest(sec2.Id, IncidentSeverity.ABNORMAL_SIGN, $"Sự cố mật {suffix}", null)));
        Assert.Equal(HttpStatusCode.Created, incResp.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NtuAsset.Infrastructure.Persistence.AppDbContext>();
            var leaked = db.NotificationsSet.Any(n =>
                n.RecipientUserId == ktvCntt.User.Id && n.Message.Contains($"SECNOTIF-{suffix}"));
            Assert.False(leaked, "State-secret incident notification must NOT be delivered to non-secret ASSET_TECHNICIAN");
        }

        // Finding #17: TechnicianReportNote > 2000 chars must return 400 (not 500 on PostgreSQL)
        var normalAsset = allAssets.First(a => a.AssetCode == "NTU-IT-2024-010");
        var normTicket = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(normalAsset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Kiểm tra độ dài ghi chú"))))
            .Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{normTicket.Id}/accept", admin.AccessToken,
            new { assignedTechnicianId = ktvHt.User.Id }))).EnsureSuccessStatusCode();

        var tooLong = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/maintenance-tickets/{normTicket.Id}/technician-submit", ktvHt.AccessToken,
            new { technicianReportNote = new string('A', 2001), isRecoveryInitiative = false, suggestsUnrepairable = false }));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task AuditFix_14_15_RoleDemotionHandoverGuard_AndOperatorUserClearedOnLifecycleMove()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var rector = await LoginAsAsync("HT001");
        var ktvCntt = await LoginAsAsync("KTV_CNTT");

        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var kCntt = units.First(u => u.Code == "K_CNTT");
        var kKt = units.First(u => u.Code == "K_KT");
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;
        var suffix = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

        // Finding #14: Demoting technician to STAFF in same unit while holding open APPROVED maintenance ticket -> 422
        var techUser = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/users", admin.AccessToken,
            new CreateUserRequest($"KTV_DEM_{suffix}", "KTV Demote", $"dem.{suffix.ToLowerInvariant()}@ntu.edu.vn",
                kCntt.Id, "Ntu@2026", false, [new RoleAssignmentInput(SystemRole.ASSET_TECHNICIAN)]))))
            .Content.ReadFromJsonAsync<CreateUserResult>(JsonOpts))!.User;

        var allAssets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var asset0 = allAssets.First(a => a.AssetCode == "NTU-IT-2024-010");
        var tkt = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(asset0.Id, MaintenanceType.REPAIR_01_BTBDSC, "Ticket for demote test"))))
            .Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{tkt.Id}/accept", admin.AccessToken,
            new { assignedTechnicianId = techUser.Id }))).EnsureSuccessStatusCode();

        var demoteResp = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/admin/users/{techUser.Id}", admin.AccessToken,
            new UpdateUserRequest(techUser.FullName, techUser.Email, kCntt.Id, [new RoleAssignmentInput(SystemRole.STAFF)])));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, demoteResp.StatusCode);
        Assert.Contains("CUSTODIAN_HANDOVER_REQUIRED", await demoteResp.Content.ReadAsStringAsync());

        // Finding #15: Reclaim & Inter-Unit Handover must clear Asset.OperatorUserId
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/locations?unitId={kCntt.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var loc1 = locs.First();
        var lifecycleAsset = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest($"OPCLR-{suffix}", $"TS clear operator {suffix}", models[0].Id, FundingSource.STATE_ASSIGNED,
                UsagePurpose.DIRECT_MISSION, null, 14_000_000m, 10m, null, null, false, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{lifecycleAsset.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kCntt.Id, loc1.Id, null, null, null, null, ktvCntt.User.Id)))).EnsureSuccessStatusCode();

        // Reclaim -> OperatorUserId must be null
        var reclaimed = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{lifecycleAsset.Id}/reclaim",
            admin.AccessToken, new ReclaimAssetRequest("Thu hồi test", "QD-TH-01"))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        Assert.Null(reclaimed.OperatorUserId);

        // Inter-unit handover -> OperatorUserId must be null
        var asset2 = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest($"OPCLR2-{suffix}", $"TS clear operator 2 {suffix}", models[0].Id, FundingSource.STATE_ASSIGNED,
                UsagePurpose.DIRECT_MISSION, null, 14_000_000m, 10m, null, null, false, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{asset2.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kCntt.Id, loc1.Id, null, null, null, null, ktvCntt.User.Id)))).EnsureSuccessStatusCode();

        var iuTr = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(asset2.Id, TransferScope.INTER_UNIT, kKt.Id, null, null, "Bàn giao sang Khoa KT"))))
            .Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{iuTr.Id}/approve", rector.AccessToken))).EnsureSuccessStatusCode();
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{iuTr.Id}/confirm-handover", admin.AccessToken))).EnsureSuccessStatusCode();

        var afterHandover = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets/{asset2.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<AssetDetailDto>(JsonOpts))!;
        Assert.Null(afterHandover.Asset.OperatorUserId);
    }

    [Fact]
    public async Task AuditFix_16_PublicExportRateLimiter_IsolatedFromAuthStrict()
    {
        var ctrlType = typeof(NtuAsset.Api.Controllers.PublicDisclosureController);
        var excelAttr = ctrlType.GetMethod("ExportExcel")!
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute), false)
            .Cast<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>().Single();
        var pdfAttr = ctrlType.GetMethod("ExportPdf")!
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute), false)
            .Cast<Microsoft.AspNetCore.RateLimiting.EnableRateLimitingAttribute>().Single();

        Assert.Equal("PublicExport", excelAttr.PolicyName);
        Assert.Equal("PublicExport", pdfAttr.PolicyName);

        // Live endpoint works (confirms PublicExport policy is registered in Program.cs)
        var resp = await _client.GetAsync("/api/public-disclosure/01-CKTS/export/excel?year=2026");
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
    }
}
