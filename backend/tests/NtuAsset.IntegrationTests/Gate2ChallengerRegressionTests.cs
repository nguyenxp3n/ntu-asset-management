using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;

namespace NtuAsset.IntegrationTests;

/// <summary>
/// Gate 2 Empirical Challenger regression tests targeting newly uncovered concurrency,
/// FK integrity, validation, overflow, and state-machine defects.
/// </summary>
public class Gate2ChallengerRegressionTests : IClassFixture<NtuTestFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public Gate2ChallengerRegressionTests(NtuTestFactory factory) => _client = factory.CreateClient();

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

    private async Task<AssetDto> CreateAndAllocateAssetAsync(string token, string code, Guid modelId, Guid unitId, Guid locId)
    {
        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", token,
            new CreateAssetRequest(code, $"Asset {code}", modelId, FundingSource.INVESTMENT_PURCHASE,
                UsagePurpose.DIRECT_MISSION, null, 15_000_000m, 20m, null, null, false, false, false, null, null)));
        createResp.EnsureSuccessStatusCode();
        var asset = (await createResp.Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;

        var allocResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{asset.Id}/allocate", token,
            new AllocateAssetRequest(unitId, locId, null, new DateOnly(2026, 12, 1), $"QD-{code}", "Challenger test")));
        allocResp.EnsureSuccessStatusCode();
        return (await allocResp.Content.ReadFromJsonAsync<AllocateAssetResult>(JsonOpts))!.Asset;
    }

    [Fact]
    public async Task ScanAuditQr_AfterFinalizeMissing_ClearsPendingAdjustmentStatus()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;

        var unitResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/org-units", admin.AccessToken,
            new CreateOrgUnitRequest("CHAL_AUDIT_U", "Đơn vị Kiểm kê Cô lập", null, UnitLevel.AFFILIATED_UNIT, false)));
        unitResp.EnsureSuccessStatusCode();
        var dedicatedUnit = (await unitResp.Content.ReadFromJsonAsync<OrganizationUnitDto>(JsonOpts))!;

        var locResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/locations", admin.AccessToken,
            new CreateLocationRequest("CHAL_AUDIT_L", "Phòng Kiểm kê Cô lập", dedicatedUnit.Id, null, LocationType.ROOM, false)));
        locResp.EnsureSuccessStatusCode();
        var dedicatedLoc = (await locResp.Content.ReadFromJsonAsync<LocationDto>(JsonOpts))!;

        var pcModel = models.First(m => m.Code == "MOD_PC_DELL").Id;
        var asset = await CreateAndAllocateAssetAsync(admin.AccessToken, "CHAL-AUDIT-SYNC", pcModel, dedicatedUnit.Id, dedicatedLoc.Id);

        var session = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Audit Sync Test", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, dedicatedUnit.Id))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;

        // Finalize scan without scanning -> item becomes MISSING + PENDING_APPROVAL
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/reconcile", admin.AccessToken));

        // Now find and scan the asset as MATCHED at expected location
        var scanResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/scan", admin.AccessToken,
            new ScanAuditQrRequest(asset.QrCode, dedicatedLoc.Id, null, "Found after reconcile")));
        scanResp.EnsureSuccessStatusCode();
        var scanResult = (await scanResp.Content.ReadFromJsonAsync<ScanAuditResponse>(JsonOpts))!;
        Assert.Equal(AuditResult.MATCHED, scanResult.Item.Result);
        Assert.Equal(AdjustmentStatus.NONE, scanResult.Item.AdjustmentStatus);

        // Session must now be closeable without pending adjustments blocking it
        var closeResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/close", admin.AccessToken));
        Assert.Equal(HttpStatusCode.OK, closeResp.StatusCode);
    }

    [Fact]
    public async Task AssignLicenseSeat_ConcurrentRequests_NeverExceedTotalSeats()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var assets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var cntt = units.First(u => u.Code == "K_CNTT").Id;

        var lic = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/licenses", admin.AccessToken,
            new CreateLicenseRequest("CHAL-LIC-1SEAT", "Single Seat License", "Vendor", "KEY-1", 1, null, 1_000_000m, cntt))))
            .Content.ReadFromJsonAsync<SoftwareLicenseDto>(JsonOpts))!;

        var targets = assets.Take(6).ToList();
        var tasks = targets.Select(a =>
            _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/licenses/{lic.Id}/assign", admin.AccessToken,
                new AssignLicenseRequest(a.Id, null)))).ToList();

        var responses = await Task.WhenAll(tasks);
        var successCount = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1, successCount);

        var detail = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/licenses/{lic.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<SoftwareLicenseDetailDto>(JsonOpts))!;
        Assert.Equal(1, detail.License.AssignedSeats);
    }

    [Fact]
    public async Task CreateBulkTransferMinute_Rejects404_WhenAnyAssetIdMissing()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;

        var cntt = units.First(u => u.Code == "K_CNTT").Id;
        var loc = locs.First(l => l.Code == "G8_301").Id;
        var asset = await CreateAndAllocateAssetAsync(admin.AccessToken, "CHAL-BM-PARTIAL", models.First(m => m.Code == "MOD_PC_DELL").Id, cntt, loc);

        var resp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers/bulk-minute", admin.AccessToken,
            new CreateBulkTransferMinuteRequest("BB-PARTIAL-404", DateOnly.FromDateTime(DateTime.UtcNow),
                cntt, loc, null, false, "Partial invalid GUID", [asset.Id, Guid.NewGuid()])));

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task CreateTransfer_Rejects404_WhenToLocationOrAssignedUserMissing()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;

        var cntt = units.First(u => u.Code == "K_CNTT").Id;
        var loc = locs.First(l => l.Code == "G8_301").Id;
        var asset = await CreateAndAllocateAssetAsync(admin.AccessToken, "CHAL-TR-FK", models.First(m => m.Code == "MOD_PC_DELL").Id, cntt, loc);

        var badLocResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(asset.Id, TransferScope.INTRA_UNIT, cntt, Guid.NewGuid(), null, "Bad loc")));
        Assert.Equal(HttpStatusCode.NotFound, badLocResp.StatusCode);

        var badUserResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(asset.Id, TransferScope.INTRA_UNIT, cntt, loc, Guid.NewGuid(), "Bad user")));
        Assert.Equal(HttpStatusCode.NotFound, badUserResp.StatusCode);
    }

    [Fact]
    public async Task AuditSession_Rejects404_WhenScopeUnitOrActualLocationMissing()
    {
        var admin = await LoginAsAsync("ADMIN01");

        var badScopeResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Bad Scope Unit", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, Guid.NewGuid())));
        Assert.Equal(HttpStatusCode.NotFound, badScopeResp.StatusCode);

        var session = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Valid Scope", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, null))))
            .Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;

        var badScanLoc = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/scan", admin.AccessToken,
            new ScanAuditQrRequest("NONEXISTENT-QR", Guid.NewGuid(), null, "Bad loc")));
        Assert.Equal(HttpStatusCode.NotFound, badScanLoc.StatusCode);
    }

    [Fact]
    public async Task CreateAsset_Rejects404ForMissingReplacesAsset_And400ForNegativeDepreciation()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;
        var pcModelId = models.First(m => m.Code == "MOD_PC_DELL").Id;

        var badReplaces = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("CHAL-BAD-REP", "Bad Replaces", pcModelId, FundingSource.INVESTMENT_PURCHASE,
                UsagePurpose.DIRECT_MISSION, null, 10_000_000m, 20m, null, null, false, false, false, Guid.NewGuid(), null)));
        Assert.Equal(HttpStatusCode.NotFound, badReplaces.StatusCode);

        var negDep = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("CHAL-NEG-DEP", "Negative Dep", pcModelId, FundingSource.INVESTMENT_PURCHASE,
                UsagePurpose.DIRECT_MISSION, null, 10_000_000m, -25m, null, null, false, false, false, null, null)));
        Assert.Equal(HttpStatusCode.BadRequest, negDep.StatusCode);
    }

    [Fact]
    public async Task DeleteUnit_DeleteLocation_DeleteUser_Reject422_WhenReferencedBySecondaryTables()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var sec = await LoginAsAsync("BV001");
        var rector = await LoginAsAsync("HT001");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;

        var cntt = units.First(u => u.Code == "K_CNTT").Id;
        var kKt = units.First(u => u.Code == "K_KT").Id;
        var g8Loc = locs.First(l => l.Code == "G8_301").Id;
        var g3Loc = locs.First(l => l.Code == "G3_301").Id;
        var pcModelId = models.First(m => m.Code == "MOD_PC_DELL").Id;

        // 1. Unit referenced ONLY by AuditSession.ScopeUnitId
        var unitAudit = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/org-units", admin.AccessToken,
            new CreateOrgUnitRequest("CHAL_U_AUDIT", "Unit Audit Ref", null, UnitLevel.AFFILIATED_UNIT, false))))
            .Content.ReadFromJsonAsync<OrganizationUnitDto>(JsonOpts))!;
        await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Scoped Session", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, unitAudit.Id)));
        var delUnitAudit = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/org-units/{unitAudit.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, delUnitAudit.StatusCode);

        // 2. Location referenced ONLY by TransferMinuteItem.FromLocationId
        var locMin = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/locations", admin.AccessToken,
            new CreateLocationRequest("CHAL_L_MIN", "Loc Min Ref", cntt, null, LocationType.ROOM, false))))
            .Content.ReadFromJsonAsync<LocationDto>(JsonOpts))!;
        var aBase = await CreateAndAllocateAssetAsync(admin.AccessToken, "CHAL-LMIN-BASE", pcModelId, cntt, g8Loc);
        var aMoved = await CreateAndAllocateAssetAsync(admin.AccessToken, "CHAL-LMIN-MOVE", pcModelId, cntt, locMin.Id);
        var bm = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers/bulk-minute", admin.AccessToken,
            new CreateBulkTransferMinuteRequest("BB-LMIN-1", DateOnly.FromDateTime(DateTime.UtcNow), cntt, g8Loc, null, false, "Base", [aBase.Id]))))
            .Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{bm.Id}/items", admin.AccessToken,
            new AddTransferMinuteItemsRequest([aMoved.Id], g8Loc, null)));
        // Inter-unit transfer aMoved away so HomeLocationId & CurrentLocationId move to g3Loc
        var trAway = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(aMoved.Id, TransferScope.INTER_UNIT, kKt, g3Loc, null, "Move away"))))
            .Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{trAway.Id}/approve", rector.AccessToken));
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{trAway.Id}/confirm-handover", admin.AccessToken));
        var delLocMin = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/locations/{locMin.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, delLocMin.StatusCode);

        // 3. User referenced ONLY by GatePassLog.CarrierUserId
        var carrier = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/users", admin.AccessToken,
            new CreateUserRequest("CHAL_CARRIER", "Carrier Only", "chal_carrier@ntu.edu.vn", cntt, "Pass@2026", false, [new RoleAssignmentInput(SystemRole.STAFF)]))))
            .Content.ReadFromJsonAsync<CreateUserResult>(JsonOpts))!.User;
        await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/gate-passes/check-out", sec.AccessToken,
            new CreateGatePassRequest(aBase.QrCode, carrier.Id, "Carry out")));
        var delCarrier = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/admin/users/{carrier.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, delCarrier.StatusCode);
    }

    [Fact]
    public async Task CreateDisposal_Rejects422_WhenAssetAlreadyPendingDisposal()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;

        var asset = await CreateAndAllocateAssetAsync(admin.AccessToken, "CHAL-DISP-DUP",
            models.First(m => m.Code == "MOD_PC_DELL").Id,
            units.First(u => u.Code == "K_CNTT").Id,
            locs.First(l => l.Code == "G8_301").Id);

        var first = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", admin.AccessToken,
            new CreateDisposalRequest(asset.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "First")));
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var second = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", admin.AccessToken,
            new CreateDisposalRequest(asset.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "Duplicate")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, second.StatusCode);
    }

    [Fact]
    public async Task DeleteContract_Rejects422_WhenCompleted_AndCheckInGate_Rejects422_WhenAlreadyReturned()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var finance = await LoginAsAsync("TC001");
        var sec = await LoginAsAsync("BV001");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;

        var asset = await CreateAndAllocateAssetAsync(admin.AccessToken, "CHAL-CON-GP",
            models.First(m => m.Code == "MOD_PC_DELL").Id,
            units.First(u => u.Code == "K_CNTT").Id,
            locs.First(l => l.Code == "G8_301").Id);

        // 1. Completed contract cannot be deleted
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var contract = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/exploitation-contracts", admin.AccessToken,
            new CreateExploitationContractRequest("DA-CHAL-DEL", "HD-CHAL-DEL", asset.Id, null, "Partner",
                LeaseMethod.DIRECT_LEASE, today, today.AddDays(10), 10_000_000m, 0m, 0m, 0m, 0m, true))))
            .Content.ReadFromJsonAsync<ExploitationContractDto>(JsonOpts))!;
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/exploitation-contracts/{contract.Id}/close", finance.AccessToken,
            new CloseContractRequest(0m)));

        var delContract = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/exploitation-contracts/{contract.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, delContract.StatusCode);

        // 2. Gate pass cannot be checked in twice
        var gp = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/gate-passes/check-out", sec.AccessToken,
            new CreateGatePassRequest(asset.QrCode, admin.User.Id, "Carry"))))
            .Content.ReadFromJsonAsync<GatePassLogDto>(JsonOpts))!;
        var in1 = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/gate-passes/{gp.Id}/check-in", sec.AccessToken));
        Assert.Equal(HttpStatusCode.OK, in1.StatusCode);
        var in2 = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/gate-passes/{gp.Id}/check-in", sec.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, in2.StatusCode);
    }

    [Fact]
    public async Task MaintenanceAndIncident_Reject422_ForLiquidatedAsset()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var rector = await LoginAsAsync("HT001");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;
        var locs = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts))!;
        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;

        var asset = await CreateAndAllocateAssetAsync(admin.AccessToken, "CHAL-TERM-OPS",
            models.First(m => m.Code == "MOD_PC_DELL").Id,
            units.First(u => u.Code == "K_CNTT").Id,
            locs.First(l => l.Code == "G8_301").Id);

        var disp = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", admin.AccessToken,
            new CreateDisposalRequest(asset.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "Liquidate"))))
            .Content.ReadFromJsonAsync<DisposalRequestDto>(JsonOpts))!;
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/approve", rector.AccessToken,
            new ApproveDisposalRequest("QD-TERM")));
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(100_000m, 0m, false, null, null, null)));

        var maintResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(asset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Repair liquidated")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, maintResp.StatusCode);

        var incResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", admin.AccessToken,
            new CreateIncidentRequest(asset.Id, IncidentSeverity.DAMAGED, "Incident liquidated", null)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, incResp.StatusCode);
    }

    [Fact]
    public async Task RevalueAsset_Rejects400OnNumericOverflow_AndFeedbackRejects400OnBlankInput()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var finance = await LoginAsAsync("TC001");
        var assets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var target = assets.First(a => a.Status == AssetStatus.IN_USE);

        // Exceeds SQL numeric(18,2) max (< 10^16)
        var ovfResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{target.Id}/revaluations", finance.AccessToken,
            new CreateRevaluationRequest(RevaluationReason.OTHER, 10_000_000_000_000_000m, "QD-OVF", "Overflow")));
        Assert.Equal(HttpStatusCode.BadRequest, ovfResp.StatusCode);

        var blankFb = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/feedbacks", admin.AccessToken,
            new CreateFeedbackRequest("   ", "   ")));
        Assert.Equal(HttpStatusCode.BadRequest, blankFb.StatusCode);
    }

    [Fact]
    public async Task RunPeriodicDepreciation_RejectsDuplicatePeriodLabel()
    {
        var finance = await LoginAsAsync("TC001");
        var first = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/depreciation/run", finance.AccessToken,
            new RunDepreciationRequest(3, "CHAL-DEP-Q4-2026")));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var second = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/depreciation/run", finance.AccessToken,
            new RunDepreciationRequest(3, "CHAL-DEP-Q4-2026")));
        Assert.True(second.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity,
            $"Expected 409 or 422 on duplicate depreciation period, got {(int)second.StatusCode}");
    }
}
