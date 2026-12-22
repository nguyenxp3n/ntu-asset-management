using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;

namespace NtuAsset.IntegrationTests;

public class FullCrudModulesTests : IClassFixture<NtuTestFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public FullCrudModulesTests(NtuTestFactory factory) => _client = factory.CreateClient();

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
    public async Task Foundation_FullCrud_OrgUnit_Location_User_Delegation()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var rector = await LoginAsAsync("HT001");

        // 1. OrgUnit: Create -> Detail -> Update -> Delete
        var createUnit = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/org-units", admin.AccessToken,
            new CreateOrgUnitRequest("TEST_CRUD_UNIT", "Đơn vị kiểm thử CRUD", null, UnitLevel.AFFILIATED_UNIT, false)));
        Assert.Equal(HttpStatusCode.Created, createUnit.StatusCode);
        var unit = (await createUnit.Content.ReadFromJsonAsync<OrganizationUnitDto>(JsonOpts))!;

        var detailUnit = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/org-units/{unit.Id}", admin.AccessToken));
        detailUnit.EnsureSuccessStatusCode();
        var unitDetail = (await detailUnit.Content.ReadFromJsonAsync<OrgUnitDetailDto>(JsonOpts))!;
        Assert.Equal("TEST_CRUD_UNIT", unitDetail.Unit.Code);

        var updUnit = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/org-units/{unit.Id}", admin.AccessToken,
            new UpdateOrgUnitRequest("Đơn vị kiểm thử CRUD (Đã sửa)", null, UnitLevel.AFFILIATED_UNIT, true, true)));
        updUnit.EnsureSuccessStatusCode();

        // 2. Location under G3: Create -> Detail -> Update -> Safe block parent delete -> Delete child -> Delete unit
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);
        var g3 = locs!.First(l => l.Code == "G3");

        var createRoom = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/locations", admin.AccessToken,
            new CreateLocationRequest("G3_999", "Phòng G3.999", unit.Id, g3.Id, LocationType.ROOM, true)));
        Assert.Equal(HttpStatusCode.Created, createRoom.StatusCode);
        var room = (await createRoom.Content.ReadFromJsonAsync<LocationDto>(JsonOpts))!;

        // Cannot delete unit while it owns a room
        var blockedUnitDel = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/org-units/{unit.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedUnitDel.StatusCode);

        var detailRoom = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/locations/{room.Id}", admin.AccessToken));
        detailRoom.EnsureSuccessStatusCode();

        var updRoom = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/locations/{room.Id}", admin.AccessToken,
            new UpdateLocationRequest("Phòng G3.999 (Lab mới)", unit.Id, g3.Id, LocationType.LAB, false, true)));
        updRoom.EnsureSuccessStatusCode();

        var delRoom = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/locations/{room.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.NoContent, delRoom.StatusCode);

        // 3. User: Create -> Detail -> Delete (no activity yet -> allowed)
        var createUser = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/users", admin.AccessToken,
            new CreateUserRequest("TMP_CRUD_01", "Cán bộ kiểm thử CRUD", "tmp.crud01@ntu.edu.vn", unit.Id,
                "Ntu@202699", true, [new RoleAssignmentInput(SystemRole.STAFF)])));
        Assert.Equal(HttpStatusCode.Created, createUser.StatusCode);
        var createdUser = (await createUser.Content.ReadFromJsonAsync<CreateUserResult>(JsonOpts))!;

        var detailUser = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/admin/users/{createdUser.User.Id}", admin.AccessToken));
        detailUser.EnsureSuccessStatusCode();

        var delUser = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/admin/users/{createdUser.User.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.NoContent, delUser.StatusCode);

        // Now deleting the empty unit succeeds
        var delUnit = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/org-units/{unit.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.NoContent, delUnit.StatusCode);

        // 4. Delegation: Create -> Detail -> Update -> Revoke
        var users = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/admin/users", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AdminUserDto>>(JsonOpts);
        var pht = users!.First(u => u.EmployeeCode == "PHT001");

        var createDel = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/delegations", rector.AccessToken,
            new CreateDelegationRequest(rector.User.Id, pht.Id, "TRANSFER", "UQ-CRUD-01",
                DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(10))));
        Assert.Equal(HttpStatusCode.Created, createDel.StatusCode);
        var deleg = (await createDel.Content.ReadFromJsonAsync<DelegationDto>(JsonOpts))!;

        var getDel = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/admin/delegations/{deleg.Id}", rector.AccessToken));
        getDel.EnsureSuccessStatusCode();

        var updDel = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/admin/delegations/{deleg.Id}", rector.AccessToken,
            new UpdateDelegationRequest("ALL", "UQ-CRUD-01-REV", DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(20))));
        updDel.EnsureSuccessStatusCode();

        var revDel = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/admin/delegations/{deleg.Id}", rector.AccessToken));
        Assert.Equal(HttpStatusCode.NoContent, revDel.StatusCode);
    }

    [Fact]
    public async Task Catalog_Asset_Inventory_FullCrud_AndSafeDeleteGuards()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var unitId = units!.First(u => u.Code == "P_HTCNTT").Id;

        // Category -> Quota -> Model -> Asset (IN_STOCK)
        var cat = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/categories", admin.AccessToken,
            new CreateCategoryRequest("CAT_CRUD", "Danh mục CRUD", AssetClass.TANGIBLE, false, 15m, 60, "{}"))))
            .Content.ReadFromJsonAsync<AssetCategoryDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/categories/{cat.Id}", admin.AccessToken))).IsSuccessStatusCode);
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/categories/{cat.Id}", admin.AccessToken,
            new UpdateCategoryRequest("Danh mục CRUD mới", AssetClass.TANGIBLE, false, 20m, 48, "{}")))).IsSuccessStatusCode);

        var quota = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/quotas", admin.AccessToken,
            new CreateQuotaRequest("DM_CRUD", "Định mức CRUD", QuotaCategory.EDU_SPECIALIZED_EQUIPMENT, cat.Id, 5, 20_000_000m))))
            .Content.ReadFromJsonAsync<QuotaStandardDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/quotas/{quota.Id}", admin.AccessToken,
            new UpdateQuotaRequest("Định mức CRUD mới", QuotaCategory.EDU_SPECIALIZED_EQUIPMENT, cat.Id, 10, 25_000_000m)))).IsSuccessStatusCode);

        var model = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/models", admin.AccessToken,
            new CreateModelRequest("MOD_CRUD", "Model CRUD", cat.Id, "NTU Lab", 180, "{}"))))
            .Content.ReadFromJsonAsync<AssetModelDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/models/{model.Id}", admin.AccessToken,
            new UpdateModelRequest("Model CRUD mới", cat.Id, "NTU Lab V2", 365, "{}")))).IsSuccessStatusCode);

        var asset = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("TS_CRUD_001", "Thiết bị kiểm thử CRUD", model.Id, FundingSource.INVESTMENT_PURCHASE,
                UsagePurpose.DIRECT_MISSION, null, 12_000_000m, null, null, null, false, false, false, null, "{}"))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;

        // Safe guard: cannot delete model while asset references it
        var blockedModelDel = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/models/{model.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedModelDel.StatusCode);

        // Delete IN_STOCK asset -> Delete model -> Delete quota -> Delete category
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/assets/{asset.Id}", admin.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/models/{model.Id}", admin.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/quotas/{quota.Id}", admin.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/categories/{cat.Id}", admin.AccessToken))).StatusCode);

        // Consumable & License full CRUD
        var cats = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/categories", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetCategoryDto>>(JsonOpts);
        var batch = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/consumables", admin.AccessToken,
            new CreateConsumableRequest("LO_CRUD_01", "Lô mực kiểm thử", cats![0].Id, unitId, true, 10, "Hộp", DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(6)), 250_000m))))
            .Content.ReadFromJsonAsync<ConsumableBatchDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/consumables/{batch.Id}", admin.AccessToken))).IsSuccessStatusCode);
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/consumables/{batch.Id}", admin.AccessToken,
            new UpdateConsumableRequest("Lô mực kiểm thử (Đã sửa)", cats[0].Id, unitId, true, "Hộp", DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(12)), 260_000m)))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/consumables/{batch.Id}", admin.AccessToken))).StatusCode);

        var lic = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/licenses", admin.AccessToken,
            new CreateLicenseRequest("LIC_CRUD_01", "Phần mềm CRUD", "Vendor A", "XXXX-1111", 5, null, 5_000_000m, unitId))))
            .Content.ReadFromJsonAsync<SoftwareLicenseDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/licenses/{lic.Id}", admin.AccessToken))).IsSuccessStatusCode);
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/licenses/{lic.Id}", admin.AccessToken,
            new UpdateLicenseRequest("Phần mềm CRUD mới", "Vendor B", "XXXX-2222", 10, null, 8_000_000m, unitId)))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/licenses/{lic.Id}", admin.AccessToken))).StatusCode);
    }

    [Fact]
    public async Task Lifecycle_Operations_PublicDisclosure_FullCrud()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var cats = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/categories", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetCategoryDto>>(JsonOpts);

        var activeAsset = assets!.First(a => a.Status == AssetStatus.IN_USE && !a.IsUnderLeaseOrJv);
        var otherUnit = units!.First(u => u.Id != activeAsset.ManagingUnitId);

        // 1. Transfer: Create -> Detail -> Update -> Delete
        var tr = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(activeAsset.Id, TransferScope.INTER_UNIT, otherUnit.Id, null, null, "Lý do CRUD"))))
            .Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/transfers/{tr.Id}", admin.AccessToken))).IsSuccessStatusCode);
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/transfers/{tr.Id}", admin.AccessToken,
            new UpdateTransferRequest(otherUnit.Id, null, null, "Lý do CRUD cập nhật")))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/transfers/{tr.Id}", admin.AccessToken))).StatusCode);

        // 2. Procurement Plan: Create -> Detail -> Update -> Delete
        var plan = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/procurement-plans", admin.AccessToken,
            new CreateProcurementPlanRequest(2027, otherUnit.Id, BudgetSource.CAREER_DEV_FUND, "Kế hoạch CRUD", null,
                [new ProcurementLineItem(cats![0].Id, "Máy chiếu CRUD", 2, 12_000_000m)]))))
            .Content.ReadFromJsonAsync<ProcurementPlanDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/procurement-plans/{plan.Id}", admin.AccessToken))).IsSuccessStatusCode);
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/procurement-plans/{plan.Id}", admin.AccessToken,
            new UpdateProcurementPlanRequest(2027, BudgetSource.CAREER_DEV_FUND, "Kế hoạch CRUD mới", "Bổ sung",
                [new ProcurementLineItem(cats[0].Id, "Máy chiếu CRUD", 3, 12_000_000m)])))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/procurement-plans/{plan.Id}", admin.AccessToken))).StatusCode);

        // 3. Maintenance + Incident + UsageLog + Regulation + Feedback full CRUD
        var mt = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(activeAsset.Id, MaintenanceType.PREVENTIVE_OEM, "Lỗi CRUD"))))
            .Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/maintenance-tickets/{mt.Id}", admin.AccessToken))).IsSuccessStatusCode);
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/maintenance-tickets/{mt.Id}", admin.AccessToken,
            new UpdateMaintenanceRequest(MaintenanceType.REPAIR_01_BTBDSC, "Lỗi CRUD cập nhật")))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/maintenance-tickets/{mt.Id}", admin.AccessToken))).StatusCode);

        var inc = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", admin.AccessToken,
            new CreateIncidentRequest(activeAsset.Id, IncidentSeverity.ABNORMAL_SIGN, "Sự cố CRUD", null))))
            .Content.ReadFromJsonAsync<IncidentReportDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/incidents/{inc.Id}", admin.AccessToken,
            new UpdateIncidentRequest(IncidentSeverity.DAMAGED, "Sự cố CRUD cập nhật", null)))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/incidents/{inc.Id}", admin.AccessToken))).StatusCode);

        var usage = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/usage-logs", admin.AccessToken,
            new CreateUsageLogRequest(activeAsset.Id, DateOnly.FromDateTime(DateTime.UtcNow), 4m, 1, "Ca sáng"))))
            .Content.ReadFromJsonAsync<AssetUsageLogDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/usage-logs/{usage.Id}", admin.AccessToken,
            new UpdateUsageLogRequest(DateOnly.FromDateTime(DateTime.UtcNow), 6m, 2, "Ca sáng + chiều")))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/usage-logs/{usage.Id}", admin.AccessToken))).StatusCode);

        var reg = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/regulations", admin.AccessToken,
            new CreateRegulationRequest("TB-99/ĐHNT", "Thông báo kiểm thử CRUD", "Nội bộ NTU", DateOnly.FromDateTime(DateTime.UtcNow), "Tóm tắt", null))))
            .Content.ReadFromJsonAsync<RegulationDocumentDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/regulations/{reg.Id}", admin.AccessToken,
            new UpdateRegulationRequest("TB-99/ĐHNT", "Thông báo kiểm thử CRUD (Sửa)", "Nội bộ NTU", DateOnly.FromDateTime(DateTime.UtcNow), "Tóm tắt mới", null)))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/regulations/{reg.Id}", admin.AccessToken))).StatusCode);

        var fb = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/feedbacks", admin.AccessToken,
            new CreateFeedbackRequest("Góp ý CRUD", "Nội dung góp ý"))))
            .Content.ReadFromJsonAsync<FeedbackSuggestionDto>(JsonOpts))!;
        Assert.True((await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/feedbacks/{fb.Id}", admin.AccessToken,
            new UpdateFeedbackRequest("Góp ý CRUD (Sửa)", "Nội dung mới")))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/feedbacks/{fb.Id}", admin.AccessToken))).StatusCode);
    }

    [Fact]
    public async Task F014_OrgUnitAndLocationUpdate_RejectsParentCycles()
    {
        var admin = await LoginAsAsync("ADMIN01");

        // OrgUnit hierarchy: UnitA -> UnitB
        var unitA = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/org-units", admin.AccessToken,
            new CreateOrgUnitRequest("CYC_UNIT_A", "Đơn vị Vòng lặp A", null, UnitLevel.AFFILIATED_UNIT, false))))
            .Content.ReadFromJsonAsync<OrganizationUnitDto>(JsonOpts))!;
        var unitB = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/org-units", admin.AccessToken,
            new CreateOrgUnitRequest("CYC_UNIT_B", "Đơn vị Vòng lặp B", unitA.Id, UnitLevel.SUB_UNIT, false))))
            .Content.ReadFromJsonAsync<OrganizationUnitDto>(JsonOpts))!;

        // Self-parent rejected (400)
        var selfUnitResp = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/org-units/{unitA.Id}", admin.AccessToken,
            new UpdateOrgUnitRequest(unitA.Name, unitA.Id, unitA.Level, false, true)));
        Assert.Equal(HttpStatusCode.BadRequest, selfUnitResp.StatusCode);

        // Indirect cycle A -> B -> A rejected (400)
        var cycUnitResp = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/org-units/{unitA.Id}", admin.AccessToken,
            new UpdateOrgUnitRequest(unitA.Name, unitB.Id, unitA.Level, false, true)));
        Assert.Equal(HttpStatusCode.BadRequest, cycUnitResp.StatusCode);

        // Location hierarchy: LocA -> LocB
        var locA = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/locations", admin.AccessToken,
            new CreateLocationRequest("CYC_LOC_A", "Tòa nhà Vòng lặp A", unitA.Id, null, LocationType.BUILDING, false))))
            .Content.ReadFromJsonAsync<LocationDto>(JsonOpts))!;
        var locB = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/locations", admin.AccessToken,
            new CreateLocationRequest("CYC_LOC_B", "Phòng Vòng lặp B", unitA.Id, locA.Id, LocationType.ROOM, false))))
            .Content.ReadFromJsonAsync<LocationDto>(JsonOpts))!;

        // Self-parent rejected (400)
        var selfLocResp = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/locations/{locA.Id}", admin.AccessToken,
            new UpdateLocationRequest(locA.Name, unitA.Id, locA.Id, LocationType.BUILDING, false, true)));
        Assert.Equal(HttpStatusCode.BadRequest, selfLocResp.StatusCode);

        // Indirect cycle LocA -> LocB -> LocA rejected (400)
        var cycLocResp = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/locations/{locA.Id}", admin.AccessToken,
            new UpdateLocationRequest(locA.Name, unitA.Id, locB.Id, LocationType.BUILDING, false, true)));
        Assert.Equal(HttpStatusCode.BadRequest, cycLocResp.StatusCode);
    }
}
