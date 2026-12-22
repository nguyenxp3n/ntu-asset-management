using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;

namespace NtuAsset.IntegrationTests;

public class Phase4OperationsTests : IClassFixture<NtuTestFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public Phase4OperationsTests(NtuTestFactory factory) => _client = factory.CreateClient();

    private async Task<LoginResponse> LoginAsAsync(string code)
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(code, "Ntu@2026"));
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<LoginResponse>(JsonOpts))!;
    }

    private HttpRequestMessage AuthReq(HttpMethod method, string url, string token, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) req.Content = JsonContent.Create(body);
        return req;
    }

    [Fact]
    public async Task BR11_BR21_PublicDisclosureHidesStateSecret_AndExportsValidPdfAndExcel()
    {
        // Public access without auth token (Điều 10.2.a)
        var resp = await _client.GetAsync("/api/public-disclosure/01-CKTS?year=2026");
        resp.EnsureSuccessStatusCode();
        var data = await resp.Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        Assert.NotNull(data);
        Assert.True(data!.TotalRecords > 0);

        // BR-11: State secret asset NTU-SEC-2025-001 must NEVER appear
        Assert.DoesNotContain(data.Rows, r => r["MaTaiSan"]?.ToString() == "NTU-SEC-2025-001");

        // Export PDF (QuestPDF) & Excel (ClosedXML) must return valid binary files
        var pdfResp = await _client.GetAsync("/api/public-disclosure/01-CKTS/export/pdf?year=2026");
        pdfResp.EnsureSuccessStatusCode();
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 2000 && pdfBytes[0] == (byte)'%' && pdfBytes[1] == (byte)'P'); // %PDF header

        var xlsxResp = await _client.GetAsync("/api/public-disclosure/04-CKTS/export/excel?year=2026");
        xlsxResp.EnsureSuccessStatusCode();
        var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.True(xlsxBytes.Length > 2000);
    }

    [Fact]
    public async Task BR19_BR20_CrossUnitQrIncidentReport_AndInKindReplacementLink()
    {
        var staffCntt = await LoginAsAsync("GV001"); // Thuộc K_CNTT
        var admin = await LoginAsAsync("ADMIN01");

        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var labAsset = assets!.First(a => a.AssetCode == "NTU-LAB-2023-005"); // Thuộc TT_NCPTCNC (khác đơn vị GV001!)

        // BR-19: GV001 (K_CNTT) báo sự cố thiết bị thuộc TT_NCPTCNC -> thành công & IsCrossUnitReport = true
        var repResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", staffCntt.AccessToken,
            new CreateIncidentRequest(labAsset.Id, IncidentSeverity.ABNORMAL_SIGN, "Phát hiện rò điện khi đi ngang phòng Lab CNC01", null)));
        Assert.Equal(HttpStatusCode.Created, repResp.StatusCode);
        var inc = await repResp.Content.ReadFromJsonAsync<IncidentReportDto>(JsonOpts);
        Assert.True(inc!.IsCrossUnitReport);

        // BR-20: Xử lý bồi thường bằng hiện vật sinh tài sản mới gắn ReplacesAssetId
        var resResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/incidents/{inc.Id}/resolve", admin.AccessToken,
            new ResolveIncidentRequest(false, CompensationType.IN_KIND_REPLACEMENT, 15_000_000m,
                "Bồi thường bộ nguồn quang học mới", "BT-LAB-005", "Bộ nguồn thay thế Olympus")));
        resResp.EnsureSuccessStatusCode();
        var resolved = await resResp.Content.ReadFromJsonAsync<IncidentReportDto>(JsonOpts);
        Assert.NotNull(resolved!.ReplacementAssetId);
    }

    [Fact]
    public async Task WF08_BR13_QrAuditSession_ScansMatchedAndSurplus_ReconcilesMissing_ExportsPdf()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var finance = await LoginAsAsync("TC001");

        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê định kỳ 0h00 ngày 01/01/2027", AuditSessionType.ANNUAL_JAN01,
                new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(7)), null)));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var session = await createResp.Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts);
        Assert.True(session!.Summary.TotalItems >= 5);

        // Scan 1 known asset QR -> MATCHED
        var scan1 = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/scan", admin.AccessToken,
            new ScanAuditQrRequest("NTU-QR-NTU-IT-2024-010", null, null, "Khớp tốt")));
        scan1.EnsureSuccessStatusCode();
        var scan1Data = await scan1.Content.ReadFromJsonAsync<ScanAuditResponse>(JsonOpts);
        Assert.Equal(AuditResult.MATCHED, scan1Data!.Item.Result);

        // Scan 1 unknown QR -> SURPLUS (chờ duyệt ghi tăng BR-13)
        var scan2 = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/scan", admin.AccessToken,
            new ScanAuditQrRequest("UNKNOWN-OLD-EQUIP-99", null, null, "Phát hiện máy in ngoài sổ")));
        scan2.EnsureSuccessStatusCode();
        var scan2Data = await scan2.Content.ReadFromJsonAsync<ScanAuditResponse>(JsonOpts);
        Assert.Equal(AuditResult.SURPLUS, scan2Data!.Item.Result);
        Assert.Equal(AdjustmentStatus.PENDING_APPROVAL, scan2Data.Item.AdjustmentStatus);

        // Finalize scan -> unscanned items become MISSING
        var reconResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/reconcile", finance.AccessToken));
        reconResp.EnsureSuccessStatusCode();
        var recon = await reconResp.Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts);
        Assert.True(recon!.Summary.MissingCount > 0);

        // Approve surplus adjustment (BR-13)
        var appResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/items/{scan2Data.Item.Id}/approve", finance.AccessToken));
        appResp.EnsureSuccessStatusCode();

        // Export Audit Session PDF
        var pdfResp = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/audit-sessions/{session.Summary.Id}/pdf", admin.AccessToken));
        pdfResp.EnsureSuccessStatusCode();
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 2000 && pdfBytes[0] == (byte)'%');
    }

    [Fact]
    public async Task BR10_BR18_ExploitationContractValidation_DocsAndDirectLeaseLimitsAndExtension()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var asset = assets!.First(a => a.AssetCode == "NTU-IT-2026-001");

        // BR-18: Thiếu 3 hồ sơ Đề án -> chặn 422
        var missingDocs = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-01", "HD-01", asset.Id, null, "Partner A",
                LeaseMethod.DIRECT_LEASE, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 15), 20_000_000m,
                1_000_000m, 0, 500_000m, 0, HasThreeRequiredDocs: false)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, missingDocs.StatusCode);

        // BR-10: Cho thuê trực tiếp >= 30 ngày VÀ >= 50 triệu -> chặn 422 bắt đấu giá
        var invalidDirect = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-02", "HD-02", asset.Id, null, "Partner A",
                LeaseMethod.DIRECT_LEASE, new DateOnly(2026, 6, 1), new DateOnly(2026, 8, 1), 80_000_000m,
                1_000_000m, 0, 500_000m, 0, HasThreeRequiredDocs: true)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalidDirect.StatusCode);

        // Hợp lệ: Cho thuê trực tiếp 20 ngày (< 30 ngày) -> Created
        var validCreate = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-03", "HD-03", asset.Id, null, "Partner B",
                LeaseMethod.DIRECT_LEASE, new DateOnly(2026, 6, 1), new DateOnly(2026, 6, 21), 30_000_000m,
                1_000_000m, 0, 500_000m, 0, HasThreeRequiredDocs: true)));
        Assert.Equal(HttpStatusCode.Created, validCreate.StatusCode);
        var contract = await validCreate.Content.ReadFromJsonAsync<ExploitationContractDto>(JsonOpts);

        // BR-10 Extension: Giá thấp hơn lần trước -> chặn 422
        var badExt = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/exploitation-contracts/{contract!.Id}/extend", admin.AccessToken,
            new ExtendContractRequest(new DateOnly(2026, 7, 10), 25_000_000m)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badExt.StatusCode);

        // BR-10 Extension hợp lệ: <= 20 ngày và giá >= 30tr -> OK
        var okExt = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/exploitation-contracts/{contract.Id}/extend", admin.AccessToken,
            new ExtendContractRequest(new DateOnly(2026, 7, 10), 32_000_000m)));
        okExt.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task WF03_MaintenanceTicket01BTBDSC_GeneratesPdf_AndFlagsIneffectiveRepairAlert()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var pc = assets!.First(a => a.AssetCode == "NTU-IT-2026-002");

        var create = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(pc.Id, MaintenanceType.REPAIR_01_BTBDSC, "Hỏng bo mạch chủ & nguồn")));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var ticket = await create.Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts);

        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{ticket!.Id}/accept", admin.AccessToken));
        // Chi phí sửa 15 triệu > 50% nguyên giá 22.5 triệu -> kích hoạt cảnh báo sửa không hiệu quả (ALERT-02)
        var doneResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{ticket.Id}/complete", admin.AccessToken,
            new CompleteMaintenanceRequest(15_000_000m, "Đã thay mainboard", false, false)));
        doneResp.EnsureSuccessStatusCode();
        var done = await doneResp.Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts);
        Assert.True(done!.IneffectiveRepairAlert);

        // Xuất PDF Biểu mẫu 01/BTBDSC
        var pdfResp = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/maintenance-tickets/{ticket.Id}/pdf", admin.AccessToken));
        pdfResp.EnsureSuccessStatusCode();
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 2000 && pdfBytes[0] == (byte)'%');
    }

    private async Task<AssetDto> CreateAndAllocateAssetAsync(
        string adminToken, string code, Guid modelId, Guid unitId, Guid locationId, decimal cost = 20_000_000m)
    {
        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", adminToken,
            new CreateAssetRequest(code, $"Tài sản {code}", modelId,
                FundingSource.INVESTMENT_PURCHASE, UsagePurpose.DIRECT_MISSION, null, cost, null,
                null, null, false, false, false, null, null)));
        createResp.EnsureSuccessStatusCode();
        var created = (await createResp.Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;

        var allocResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{created.Id}/allocate", adminToken,
            new AllocateAssetRequest(unitId, locationId, null, DateOnly.FromDateTime(DateTime.UtcNow), $"QD-{code}", "Test quota exception")));
        allocResp.EnsureSuccessStatusCode();
        return (await allocResp.Content.ReadFromJsonAsync<AllocateAssetResult>(JsonOpts))!.Asset;
    }

    [Fact]
    public async Task F010_OperationsRbacAndOwnership_BlocksAuditorUnrelatedEditorsAndNonGateSecurity()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var staff = await LoginAsAsync("GV001");
        var tdv = await LoginAsAsync("TDV_CNTT");
        var auditor = await LoginAsAsync("TT001");
        var security = await LoginAsAsync("BV001");

        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);

        var asset = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F010-01",
            models!.First(m => m.Code == "MOD_PC_DELL").Id,
            units!.First(u => u.Code == "K_CNTT").Id,
            locs!.First(l => l.Code == "G8_301").Id);

        // GV001 creates maintenance, incident, and usage log
        var mt = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", staff.AccessToken,
            new CreateMaintenanceRequest(asset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Lỗi bàn phím"))))
            .Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;
        var inc = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", staff.AccessToken,
            new CreateIncidentRequest(asset.Id, IncidentSeverity.ABNORMAL_SIGN, "Màn hình nhấp nháy", null))))
            .Content.ReadFromJsonAsync<IncidentReportDto>(JsonOpts))!;
        var usage = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/usage-logs", staff.AccessToken,
            new CreateUsageLogRequest(asset.Id, DateOnly.FromDateTime(DateTime.UtcNow), 2m, 1, "Ca chiều"))))
            .Content.ReadFromJsonAsync<AssetUsageLogDto>(JsonOpts))!;

        var auditSession = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê F010", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, null))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;

        // AUDITOR (TT001) blocked (403) from all mutations
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/maintenance-tickets/{mt.Id}", auditor.AccessToken,
            new UpdateMaintenanceRequest(MaintenanceType.REPAIR_01_BTBDSC, "TT sửa")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/maintenance-tickets/{mt.Id}", auditor.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/incidents/{inc.Id}", auditor.AccessToken,
            new UpdateIncidentRequest(IncidentSeverity.DAMAGED, "TT sửa", null)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/incidents/{inc.Id}", auditor.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{auditSession.Summary.Id}/scan", auditor.AccessToken,
            new ScanAuditQrRequest(asset.QrCode, null, null, null)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{auditSession.Summary.Id}/bulk-update", auditor.AccessToken,
            new BulkUpdateAuditItemsRequest([auditSession.Items[0].Id], AuditResult.MATCHED, null)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/usage-logs", auditor.AccessToken,
            new CreateUsageLogRequest(asset.Id, DateOnly.FromDateTime(DateTime.UtcNow), 1m, 1, "TT ghi")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/usage-logs/{usage.Id}", auditor.AccessToken,
            new UpdateUsageLogRequest(DateOnly.FromDateTime(DateTime.UtcNow), 3m, 1, "TT sửa")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/usage-logs/{usage.Id}", auditor.AccessToken))).StatusCode);

        // Unrelated user (TDV_CNTT) blocked (403) from editing/deleting GV001's records
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/maintenance-tickets/{mt.Id}", tdv.AccessToken,
            new UpdateMaintenanceRequest(MaintenanceType.REPAIR_01_BTBDSC, "Người khác sửa")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/maintenance-tickets/{mt.Id}", tdv.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/incidents/{inc.Id}", tdv.AccessToken,
            new UpdateIncidentRequest(IncidentSeverity.DAMAGED, "Người khác sửa", null)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/incidents/{inc.Id}", tdv.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/usage-logs/{usage.Id}", tdv.AccessToken,
            new UpdateUsageLogRequest(DateOnly.FromDateTime(DateTime.UtcNow), 3m, 1, "Người khác sửa")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/usage-logs/{usage.Id}", tdv.AccessToken))).StatusCode);

        // Gate pass: STAFF & AUDITOR blocked (403); BV001 allowed
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/gate-passes/carrier-users", staff.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/gate-passes/check-out", staff.AccessToken,
            new CreateGatePassRequest(asset.QrCode, staff.User.Id, "Mang đi sửa")))).StatusCode);

        var carriersResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/gate-passes/carrier-users", security.AccessToken));
        carriersResp.EnsureSuccessStatusCode();
        var carriers = await carriersResp.Content.ReadFromJsonAsync<List<AssignableUserDto>>(JsonOpts);
        Assert.Contains(carriers!, c => c.EmployeeCode == "GV001");

        var gpResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/gate-passes/check-out", security.AccessToken,
            new CreateGatePassRequest(asset.QrCode, staff.User.Id, "Mang đi bảo hành")));
        Assert.Equal(HttpStatusCode.Created, gpResp.StatusCode);
        var gp = (await gpResp.Content.ReadFromJsonAsync<GatePassLogDto>(JsonOpts))!;

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/gate-passes/{gp.Id}/check-in", staff.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/gate-passes/{gp.Id}/check-in", auditor.AccessToken))).StatusCode);

        var checkInResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/gate-passes/{gp.Id}/check-in", security.AccessToken));
        checkInResp.EnsureSuccessStatusCode();
        var checkedIn = await checkInResp.Content.ReadFromJsonAsync<GatePassLogDto>(JsonOpts);
        Assert.NotNull(checkedIn!.ReturnedAt);
    }

    [Fact]
    public async Task F004_F017_StateMachineGuards_MaintenanceLeasedRestore_AuditClose_AndContractClose()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var finance = await LoginAsAsync("TC001");
        var rector = await LoginAsAsync("HT001");

        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);

        var pcModelId = models!.First(m => m.Code == "MOD_PC_DELL").Id;
        var kCntt = units!.First(u => u.Code == "K_CNTT");
        var locCntt = locs!.First(l => l.Code == "G8_301");

        var leasedCandidate = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F017-LEASE", pcModelId, kCntt.Id, locCntt.Id);

        // 1. Exploitation contract create + duplicate ContractNo (409) + leased asset block (422)
        var contract = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-F017-01", "HD-F017-01", leasedCandidate.Id, null, "Đối tác F017",
                LeaseMethod.DIRECT_LEASE, new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 15), 20_000_000m,
                500_000m, 0m, 200_000m, 0m, HasThreeRequiredDocs: true))))
            .Content.ReadFromJsonAsync<ExploitationContractDto>(JsonOpts))!;
        Assert.Equal(500_000m, contract.CostDepreciation);
        Assert.Equal(200_000m, contract.CostManagement);

        // Duplicate ContractNo -> 409
        var dupContract = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-F017-02", "HD-F017-01", leasedCandidate.Id, null, "Đối tác B",
                LeaseMethod.DIRECT_LEASE, new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 15), 20_000_000m,
                0m, 0m, 0m, 0m, HasThreeRequiredDocs: true)));
        Assert.Equal(HttpStatusCode.Conflict, dupContract.StatusCode);

        // Already leased asset -> 422
        var secondOnLeased = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-F017-03", "HD-F017-02", leasedCandidate.Id, null, "Đối tác B",
                LeaseMethod.DIRECT_LEASE, new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 15), 20_000_000m,
                0m, 0m, 0m, 0m, HasThreeRequiredDocs: true)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, secondOnLeased.StatusCode);

        // 2. Maintenance state machine guards & leased-asset status restoration
        var mt = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(leasedCandidate.Id, MaintenanceType.PREVENTIVE_OEM, "Bảo trì thiết bị đang cho thuê"))))
            .Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;

        // Cannot complete before accepting (422)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{mt.Id}/complete", admin.AccessToken,
            new CompleteMaintenanceRequest(500_000m, "Chưa tiếp nhận", false, false)))).StatusCode);

        // Accept -> APPROVED; second accept blocked (422)
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{mt.Id}/accept", admin.AccessToken))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{mt.Id}/accept", admin.AccessToken))).StatusCode);

        // Complete restores LEASED_OR_JV when IsUnderLeaseOrJv == true; second complete blocked (422)
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{mt.Id}/complete", admin.AccessToken,
            new CompleteMaintenanceRequest(500_000m, "Hoàn tất bảo trì", false, false)))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{mt.Id}/complete", admin.AccessToken,
            new CompleteMaintenanceRequest(500_000m, "Lặp lại", false, false)))).StatusCode);

        var leasedAfterMaint = await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets/{leasedCandidate.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<AssetDetailDto>(JsonOpts);
        Assert.Equal(AssetStatus.LEASED_OR_JV, leasedAfterMaint!.Asset.Status);

        // 3. F-004: CloseContract transitions COMPLETED, records LesseeAddedInvestmentValue, restores IN_USE
        var closeResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/exploitation-contracts/{contract.Id}/close", finance.AccessToken,
            new CloseContractRequest(12_500_000m)));
        closeResp.EnsureSuccessStatusCode();
        var closedContract = await closeResp.Content.ReadFromJsonAsync<ExploitationContractDto>(JsonOpts);
        Assert.Equal(WorkflowStatus.COMPLETED, closedContract!.Status);
        Assert.Equal(12_500_000m, closedContract.LesseeAddedInvestmentValue);

        var assetAfterClose = await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets/{leasedCandidate.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<AssetDetailDto>(JsonOpts);
        Assert.Equal(AssetStatus.IN_USE, assetAfterClose!.Asset.Status);
        Assert.False(assetAfterClose.Asset.IsUnderLeaseOrJv);

        // UpdateContract on COMPLETED contract blocked (422)
        var updClosed = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/exploitation-contracts/{contract.Id}", admin.AccessToken,
            new UpdateExploitationContractRequest("Sửa sau đóng", LeaseMethod.DIRECT_LEASE,
                new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 15), 20_000_000m, 0m, 0m, 0m, 0m)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, updClosed.StatusCode);

        // 4. Incident resolve terminal guard (422) & duplicate replacement code (409)
        var inc1 = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", admin.AccessToken,
            new CreateIncidentRequest(leasedCandidate.Id, IncidentSeverity.DAMAGED, "Hỏng nguồn F017", null))))
            .Content.ReadFromJsonAsync<IncidentReportDto>(JsonOpts))!;
        var inc2 = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", admin.AccessToken,
            new CreateIncidentRequest(leasedCandidate.Id, IncidentSeverity.DAMAGED, "Hỏng phụ F017", null))))
            .Content.ReadFromJsonAsync<IncidentReportDto>(JsonOpts))!;

        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/incidents/{inc1.Id}/resolve", admin.AccessToken,
            new ResolveIncidentRequest(false, CompensationType.IN_KIND_REPLACEMENT, 5_000_000m, "Đổi mới", "BT-UNIQ-F017", "Nguồn mới"))))
            .EnsureSuccessStatusCode();

        // Resolving already-COMPLETED incident -> 422
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/incidents/{inc1.Id}/resolve", admin.AccessToken,
            new ResolveIncidentRequest(true, CompensationType.NONE_FORCE_MAJEURE, null, "Xử lý lại", null, null)))).StatusCode);

        // Duplicate ReplacementAssetCode -> 409
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/incidents/{inc2.Id}/resolve", admin.AccessToken,
            new ResolveIncidentRequest(false, CompensationType.IN_KIND_REPLACEMENT, 5_000_000m, "Trùng mã", "BT-UNIQ-F017", "Trùng")))).StatusCode);

        // 5. Audit session: APPROVED_APPLIED item lock & CloseAuditSession (RECONCILING -> CLOSED)
        var auditUnit = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/org-units", admin.AccessToken,
            new CreateOrgUnitRequest("UNIT_AUDIT_F017", "Đơn vị Kiểm kê F017", null, UnitLevel.AFFILIATED_UNIT, false))))
            .Content.ReadFromJsonAsync<OrganizationUnitDto>(JsonOpts))!;
        var auditLoc = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/locations", admin.AccessToken,
            new CreateLocationRequest("LOC_AUDIT_F017", "Phòng Kiểm kê F017", auditUnit.Id, null, LocationType.ROOM, false))))
            .Content.ReadFromJsonAsync<LocationDto>(JsonOpts))!;
        var auditAsset = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-AUD-F017", pcModelId, auditUnit.Id, auditLoc.Id);

        var session = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê đóng sổ F017", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, auditUnit.Id))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;
        Assert.Single(session.Items);

        // Cannot close while IN_PROGRESS (422)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{session.Summary.Id}/close", rector.AccessToken))).StatusCode);

        // Reconcile -> item becomes MISSING + PENDING_APPROVAL
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/reconcile", finance.AccessToken))).EnsureSuccessStatusCode();

        // Cannot close while PENDING_APPROVAL items remain (422)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{session.Summary.Id}/close", rector.AccessToken))).StatusCode);

        // Approve item -> APPROVED_APPLIED -> Asset becomes WRITTEN_OFF
        var itemId = session.Items[0].Id;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/items/{itemId}/approve", finance.AccessToken)))
            .EnsureSuccessStatusCode();

        // APPROVED_APPLIED item cannot be overwritten via scan or bulk-update (422)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{session.Summary.Id}/scan", admin.AccessToken,
            new ScanAuditQrRequest(auditAsset.QrCode, null, null, "Ghi đè")))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/audit-sessions/{session.Summary.Id}/bulk-update", admin.AccessToken,
            new BulkUpdateAuditItemsRequest([itemId], AuditResult.MATCHED, "Ghi đè hàng loạt")))).StatusCode);

        // Close audit session -> CLOSED
        var closedSessionResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/close", rector.AccessToken));
        closedSessionResp.EnsureSuccessStatusCode();
        var closedSession = await closedSessionResp.Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts);
        Assert.Equal(AuditSessionStatus.CLOSED, closedSession!.Summary.Status);

        // Terminal (WRITTEN_OFF) asset cannot be used to create a contract (422)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-TERM", "HD-TERM", auditAsset.Id, null, "Đối tác X",
                LeaseMethod.DIRECT_LEASE, new DateOnly(2026, 5, 1), new DateOnly(2026, 5, 10), 10_000_000m,
                0m, 0m, 0m, 0m, HasThreeRequiredDocs: true)))).StatusCode);
    }

    [Fact]
    public async Task F018_F027_PublicDisclosureYearFilter_DuplicateRegulation_AndAnonymousUnits()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var rector = await LoginAsAsync("HT001");

        // F-027: Anonymous GET /api/public-disclosure/units returns active independent-accounting units
        var unitsResp = await _client.GetAsync("/api/public-disclosure/units");
        unitsResp.EnsureSuccessStatusCode();
        var publicUnits = await unitsResp.Content.ReadFromJsonAsync<List<PublicDisclosureUnitDto>>(JsonOpts);
        Assert.Contains(publicUnits!, u => u.Code == "TT_NCPTCNC");
        Assert.Contains(publicUnits!, u => u.Code == "V_NTTS");

        // F-018: Year filtering across 01-CKTS..04-CKTS
        var f01_2026 = await (await _client.GetAsync("/api/public-disclosure/01-CKTS?year=2026")).Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        var f01_2099 = await (await _client.GetAsync("/api/public-disclosure/01-CKTS?year=2099")).Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        Assert.True(f01_2026!.TotalRecords > 0);
        Assert.Equal(0, f01_2099!.TotalRecords);

        var f02_2026 = await (await _client.GetAsync("/api/public-disclosure/02-CKTS?year=2026")).Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        var f02_1999 = await (await _client.GetAsync("/api/public-disclosure/02-CKTS?year=1999")).Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        Assert.True(f02_2026!.TotalRecords > 0);
        Assert.Equal(0, f02_1999!.TotalRecords);

        // Create & complete a disposal so 03-CKTS has a record in current year, 0 in 1999
        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var orgUnits = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);

        var dispAsset = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F018-DISP",
            models!.First(m => m.Code == "MOD_PC_DELL").Id,
            orgUnits!.First(u => u.Code == "K_KT").Id,
            locs!.First(l => l.Code == "G3_301").Id);
        var disp = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", admin.AccessToken,
            new CreateDisposalRequest(dispAsset.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "Thanh lý F018"))))
            .Content.ReadFromJsonAsync<DisposalRequestDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/approve", rector.AccessToken,
            new ApproveDisposalRequest("QD-F018")))).EnsureSuccessStatusCode();
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(2_000_000m, 0m, false, null, null, null)))).EnsureSuccessStatusCode();

        var curYear = DateTime.UtcNow.Year;
        var f03_cur = await (await _client.GetAsync($"/api/public-disclosure/03-CKTS?year={curYear}")).Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        var f03_1999 = await (await _client.GetAsync("/api/public-disclosure/03-CKTS?year=1999")).Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        Assert.True(f03_cur!.TotalRecords > 0);
        Assert.Equal(0, f03_1999!.TotalRecords);

        // 04-CKTS: create contract spanning 2026
        var leaseAsset = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F018-LEASE",
            models!.First(m => m.Code == "MOD_PC_DELL").Id,
            orgUnits!.First(u => u.Code == "K_KT").Id,
            locs!.First(l => l.Code == "G3_301").Id);
        (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-F018", "HD-F018-2026", leaseAsset.Id, null, "Đối tác F018",
                LeaseMethod.DIRECT_LEASE, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 15), 15_000_000m,
                0m, 0m, 0m, 0m, HasThreeRequiredDocs: true)))).EnsureSuccessStatusCode();

        var f04_2026 = await (await _client.GetAsync("/api/public-disclosure/04-CKTS?year=2026")).Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        var f04_1999 = await (await _client.GetAsync("/api/public-disclosure/04-CKTS?year=1999")).Content.ReadFromJsonAsync<PublicDisclosureResponse>(JsonOpts);
        Assert.True(f04_2026!.TotalRecords > 0);
        Assert.Equal(0, f04_1999!.TotalRecords);

        // F-018: Duplicate regulation DocNumber returns 409
        var dupReg = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/regulations", admin.AccessToken,
            new CreateRegulationRequest("686/QĐ-ĐHNT", "Trùng số hiệu", "REGULATION", new DateOnly(2026, 5, 11), "Test", null)));
        Assert.Equal(HttpStatusCode.Conflict, dupReg.StatusCode);
    }
}
