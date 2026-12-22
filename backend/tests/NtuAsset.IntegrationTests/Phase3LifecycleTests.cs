using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;

namespace NtuAsset.IntegrationTests;

public class Phase3LifecycleTests : IClassFixture<NtuTestFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public Phase3LifecycleTests(NtuTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<LoginResponse> LoginAsAsync(string code, string password = "Ntu@2026")
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(code, password));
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
    public async Task BR02_WF02_CreateInStock_ThenAllocateToUnit_TransitionsToInUse()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);

        var pcModel = models!.First(m => m.Code == "MOD_PC_DELL");
        var cntt = units!.First(u => u.Code == "K_CNTT");
        var lab = locs!.First(l => l.Code == "G8_301");

        // Create starts as IN_STOCK (BR-02)
        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("NTU-TEST-ALLOC-01", "PC Test Nhập kho", pcModel.Id,
                FundingSource.INVESTMENT_PURCHASE, UsagePurpose.DIRECT_MISSION, null, 20_000_000m, null,
                null, null, false, false, false, null, """{"ram":"16GB"}""")));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var asset = await createResp.Content.ReadFromJsonAsync<AssetDto>(JsonOpts);
        Assert.Equal(AssetStatus.IN_STOCK, asset!.Status);

        // Allocate transitions IN_STOCK -> IN_USE (WF-02)
        var allocResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{asset.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(cntt.Id, lab.Id, null, null, "BBBG-01/2026", null)));
        allocResp.EnsureSuccessStatusCode();
        var allocated = await allocResp.Content.ReadFromJsonAsync<AllocateAssetResult>(JsonOpts);
        Assert.Equal(AssetStatus.IN_USE, allocated!.Asset.Status);
        Assert.Equal("K_CNTT", allocated.Asset.ManagingUnitCode);
    }

    [Fact]
    public async Task BR05_BlocksTransferOfLeasedAsset_AndRejectsNonZeroPayment()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);

        var leasedAsset = assets!.First(a => a.IsUnderLeaseOrJv);
        var kKt = units!.First(u => u.Code == "K_KT");

        // Leased asset must be blocked 422
        var respLeased = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(leasedAsset.Id, TransferScope.INTER_UNIT, kKt.Id, null, null, "Thử điều chuyển TS đang cho thuê", 0m)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, respLeased.StatusCode);

        // Non-zero payment must be blocked 422
        var normalAsset = assets!.First(a => a.AssetCode == "NTU-IT-2024-010");
        var respPaid = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(normalAsset.Id, TransferScope.INTER_UNIT, kKt.Id, null, null, "Thử gắn tiền thanh toán", 5_000_000m)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, respPaid.StatusCode);
    }

    [Fact]
    public async Task WF04B_InterUnitTransfer_ApprovedByDelegatedViceRector_AndConfirmedByHT()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var users = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/admin/users", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AdminUserDto>>(JsonOpts);
        var rector = users!.First(u => u.EmployeeCode == "HT001");
        var pht = users!.First(u => u.EmployeeCode == "PHT001");

        // Grant delegation (BR-16) to PHT001 for TRANSFER
        var delResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/delegations", admin.AccessToken,
            new CreateDelegationRequest(rector.Id, pht.Id, "TRANSFER", "UQ-TRANSFER-2026",
                DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddDays(10))));
        delResp.EnsureSuccessStatusCode();

        // Pick an IN_USE asset and transfer to K_KT
        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var asset = assets!.First(a => a.AssetCode == "NTU-IT-2024-010");
        var kKt = units!.First(u => u.Code == "K_KT");

        var createTr = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(asset.Id, TransferScope.INTER_UNIT, kKt.Id, null, null, "Điều chuyển sang Khoa Kinh tế")));
        Assert.Equal(HttpStatusCode.Created, createTr.StatusCode);
        var tr = await createTr.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts);

        // Vice Rector approves using delegation (BR-16)
        var phtLogin = await LoginAsAsync("PHT001");
        var appResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{tr!.Id}/approve", phtLogin.AccessToken));
        appResp.EnsureSuccessStatusCode();
        var approvedTr = await appResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts);
        Assert.Equal(WorkflowStatus.APPROVED, approvedTr!.Status);
        Assert.Equal(rector.Id, approvedTr.ActedAsDelegateForId);

        // Phòng HT&CNTT confirms handover (BR-03) -> updates asset owner
        var confResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{tr.Id}/confirm-handover", admin.AccessToken));
        confResp.EnsureSuccessStatusCode();
        var completed = await confResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts);
        Assert.Equal(WorkflowStatus.COMPLETED, completed!.Status);

        var updatedAsset = await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets/{asset.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<AssetDetailDto>(JsonOpts);
        Assert.Equal("K_KT", updatedAsset!.Asset.ManagingUnitCode);
    }

    [Fact]
    public async Task BR06_BR08_DisposalThreshold500M_RoutesToMoet_AndDemolishCreatesSalvagedAsset()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var rector = await LoginAsAsync("HT001");
        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);

        // Building >= 500M -> PENDING_MOET_APPROVAL (BR-06)
        var building = assets!.First(a => a.AssetCode == "NTU-BLDG-2010-G6");
        var dispResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", admin.AccessToken,
            new CreateDisposalRequest(building.Id, DisposalMethod.DEMOLISH_DESTROY, DestroyTechnique.NONE, "Xuống cấp cần phá dỡ xây mới")));
        Assert.Equal(HttpStatusCode.Created, dispResp.StatusCode);
        var disp = await dispResp.Content.ReadFromJsonAsync<DisposalRequestDto>(JsonOpts);
        Assert.True(disp!.RequiresMoetApproval);
        Assert.Equal(WorkflowStatus.PENDING_MOET_APPROVAL, disp.Status);

        // Approving without MOET decision ref must fail 422
        var badApprove = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/approve", rector.AccessToken,
            new ApproveDisposalRequest(null)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badApprove.StatusCode);

        // Approving with MOET decision ref succeeds
        var okApprove = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/approve", rector.AccessToken,
            new ApproveDisposalRequest("QD-999/BGDĐT")));
        okApprove.EnsureSuccessStatusCode();

        // Complete with salvaged asset creation (BR-08) & net supplement cost (Điều 31.2)
        var completeResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(10_000_000m, 15_000_000m, true, "TH-G6-STEEL", "Thép thu hồi từ phá dỡ G6", 8_000_000m)));
        completeResp.EnsureSuccessStatusCode();
        var done = await completeResp.Content.ReadFromJsonAsync<DisposalRequestDto>(JsonOpts);
        Assert.Equal(WorkflowStatus.COMPLETED, done!.Status);
        Assert.Equal(5_000_000m, done.NetSupplementAmount);
        Assert.NotNull(done.SalvagedAssetId);
    }

    [Fact]
    public async Task BR15_BlocksDirectCostEdit_AllowsFormalRevaluation()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var finance = await LoginAsAsync("TC001");
        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var labScope = assets!.First(a => a.AssetCode == "NTU-LAB-2023-005");

        // Direct original cost edit must be rejected 422 (BR-15)
        var badPut = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/assets/{labScope.Id}", admin.AccessToken,
            new UpdateAssetRequest(labScope.Name, labScope.UsagePurpose, labScope.InsurancePolicyNo, labScope.InsuranceExpiry, false, 999_000_000m, null)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badPut.StatusCode);

        // Formal revaluation by Finance Staff succeeds
        var revalResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{labScope.Id}/revaluations", finance.AccessToken,
            new CreateRevaluationRequest(RevaluationReason.UPGRADE_EXPANSION, 310_000_000m, "QD-DGL-01/2026", "Nâng cấp cụm thấu kính quang học")));
        Assert.Equal(HttpStatusCode.Created, revalResp.StatusCode);

        var detail = await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets/{labScope.Id}", admin.AccessToken)))
            .Content.ReadFromJsonAsync<AssetDetailDto>(JsonOpts);
        Assert.Equal(310_000_000m, detail!.Asset.OriginalCost);
        Assert.Single(detail.Revaluations);
    }

    [Fact]
    public async Task BR07_ReclaimedAssetBlocksComponentModification()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);

        var create = await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("NTU-REC-01", "PC Thu Hồi", models![0].Id, FundingSource.INVESTMENT_PURCHASE, UsagePurpose.DIRECT_MISSION,
                null, 15_000_000m, null, null, null, false, false, false, null, """{"ram":"16GB"}""")))).Content.ReadFromJsonAsync<AssetDto>(JsonOpts);
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{create!.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(units!.First(u => u.Code == "K_KT").Id, locs![0].Id, null, null, "BB-REC", null)));

        // Reclaim (WF-05)
        var recResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{create.Id}/reclaim", admin.AccessToken,
            new ReclaimAssetRequest("Không còn nhu cầu sử dụng", "QD-TH-01")));
        recResp.EnsureSuccessStatusCode();

        // Attempt to change component specs while RECLAIMED -> blocked 422 (BR-07)
        var modResp = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/assets/{create.Id}", admin.AccessToken,
            new UpdateAssetRequest("PC Thu Hồi", UsagePurpose.DIRECT_MISSION, null, null, false, null, """{"ram":"8GB"}""")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, modResp.StatusCode);
    }

    [Fact]
    public async Task BR09_ExpiredConsumableCannotBeUsed_RequiresFinanceConfirmationToDispose()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var users = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/admin/users", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AdminUserDto>>(JsonOpts);
        var financeUser = users!.First(u => u.EmployeeCode == "TC001");
        var staffUser = users!.First(u => u.EmployeeCode == "GV001");

        var batches = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/consumables", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<ConsumableBatchDto>>(JsonOpts);
        var expired = batches!.First(b => b.BatchCode == "VTH-LAB-EXP01");

        // Cannot use expired batch
        var useResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/consumables/{expired.Id}/use", admin.AccessToken,
            new UseConsumableRequest(2, "Thử xuất dùng hàng hết hạn")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, useResp.StatusCode);

        // Disposing without a FINANCE_STAFF confirmer fails 422
        var badDisp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/consumables/{expired.Id}/dispose-expired", admin.AccessToken,
            new DisposeExpiredConsumableRequest(5, "Hủy hết hạn", staffUser.Id)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, badDisp.StatusCode);

        // Disposing with FINANCE_STAFF confirmer succeeds
        var okDisp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/consumables/{expired.Id}/dispose-expired", admin.AccessToken,
            new DisposeExpiredConsumableRequest(5, "Hủy hết hạn theo Điều 18.3", financeUser.Id)));
        okDisp.EnsureSuccessStatusCode();
        var updated = await okDisp.Content.ReadFromJsonAsync<ConsumableBatchDto>(JsonOpts);
        Assert.Equal(10, updated!.QuantityOnHand);
    }

    [Fact]
    public async Task WF10_BulkImportLegacyAssetsExcel_ImportsAndFlagsPendingValuation()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var tplResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets/import-template", admin.AccessToken));
        tplResp.EnsureSuccessStatusCode();
        var bytes = await tplResp.Content.ReadAsByteArrayAsync();

        using var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(content, "file", "Mau_DongBo_TaiSan_NTU.xlsx");

        var req = new HttpRequestMessage(HttpMethod.Post, "/api/assets/import") { Content = form };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin.AccessToken);
        var impResp = await _client.SendAsync(req);
        impResp.EnsureSuccessStatusCode();

        var result = await impResp.Content.ReadFromJsonAsync<BulkImportAssetsResult>(JsonOpts);
        Assert.Equal(2, result!.CreatedCount);
        Assert.Equal(1, result.PendingValuationCount); // Row 3 has empty cost -> Điều 33.1.c
        Assert.Equal(0, result.FailedCount);
    }

    private async Task<AssetDto> CreateAndAllocateAssetAsync(
        string adminToken, string code, Guid modelId, Guid unitId, Guid locationId, decimal cost = 15_000_000m)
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
    public async Task F009_ProcurementAndLifecycleRbac_BlocksUnauthorizedRolesAndCrossUnitMutations()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var finance = await LoginAsAsync("TC001");
        var rector = await LoginAsAsync("HT001");
        var staff = await LoginAsAsync("GV001");
        var auditor = await LoginAsAsync("TT001");
        var tdvCntt = await LoginAsAsync("TDV_CNTT"); // K_CNTT
        var labCoord = await LoginAsAsync("LAB001");  // TT_NCPTCNC

        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);
        var cats = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/categories", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetCategoryDto>>(JsonOpts);

        var modelId = models!.First(m => m.Code == "MOD_PC_DELL").Id;
        var kCntt = units!.First(u => u.Code == "K_CNTT");
        var kKt = units!.First(u => u.Code == "K_KT");
        var locCntt = locs!.First(l => l.Code == "G8_301");
        var locKt = locs!.First(l => l.Code == "G3_301");

        var assetCntt = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F009-CNTT", modelId, kCntt.Id, locCntt.Id);
        var assetKt = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F009-KT", modelId, kKt.Id, locKt.Id);
        var assetKt2 = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F009-KT2", modelId, kKt.Id, locKt.Id);

        // 1. UNIT_MANAGER cannot create INTER_UNIT transfer for another unit's asset (403)
        var crossCreateTr = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", tdvCntt.AccessToken,
            new CreateTransferRequest(assetKt.Id, TransferScope.INTER_UNIT, kCntt.Id, null, null, "Chuyển trái phép")));
        Assert.Equal(HttpStatusCode.Forbidden, crossCreateTr.StatusCode);

        // 2. INTER_UNIT transfer to same unit rejected (400)
        var sameUnitTr = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", tdvCntt.AccessToken,
            new CreateTransferRequest(assetCntt.Id, TransferScope.INTER_UNIT, kCntt.Id, null, null, "Cùng đơn vị")));
        Assert.Equal(HttpStatusCode.BadRequest, sameUnitTr.StatusCode);

        // 3. Valid INTER_UNIT transfer created by TDV_CNTT; unrelated UNIT_MANAGER (LAB001) cannot PUT/DELETE (403)
        var tr = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", tdvCntt.AccessToken,
            new CreateTransferRequest(assetCntt.Id, TransferScope.INTER_UNIT, kKt.Id, null, null, "Điều chuyển hợp lệ"))))
            .Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/transfers/{tr.Id}", labCoord.AccessToken,
            new UpdateTransferRequest(kKt.Id, null, null, "Sửa chéo ĐV")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/transfers/{tr.Id}", labCoord.AccessToken))).StatusCode);

        // 4. Bulk minute in K_KT -> TDV_CNTT (K_CNTT) blocked from items/lock/signed-minute (403)
        var minuteKt = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers/bulk-minute", admin.AccessToken,
            new CreateBulkTransferMinuteRequest("BB-F009-KT", null, kKt.Id, locKt.Id, null, false, "Nội bộ KT", [assetKt.Id]))))
            .Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{minuteKt.Id}/items", tdvCntt.AccessToken,
            new AddTransferMinuteItemsRequest([assetKt2.Id], null, null)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{minuteKt.Id}/lock?locked=true", tdvCntt.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/transfers/{minuteKt.Id}/signed-minute", tdvCntt.AccessToken))).StatusCode);

        // 5. Disposal cross-unit block (403)
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", tdvCntt.AccessToken,
            new CreateDisposalRequest(assetKt.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "Thanh lý chéo ĐV")))).StatusCode);

        var dispCntt = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", tdvCntt.AccessToken,
            new CreateDisposalRequest(assetCntt.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "Thanh lý CNTT"))))
            .Content.ReadFromJsonAsync<DisposalRequestDto>(JsonOpts))!;
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/disposals/{dispCntt.Id}", labCoord.AccessToken,
            new UpdateDisposalRequest(DisposalMethod.SALE_AUCTION, DestroyTechnique.NONE, "Sửa chéo ĐV")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/disposals/{dispCntt.Id}", labCoord.AccessToken))).StatusCode);

        // 6. Procurement Plan unit-scope & advance/reject RBAC
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/procurement-plans", tdvCntt.AccessToken,
            new CreateProcurementPlanRequest(2027, kKt.Id, BudgetSource.CAREER_DEV_FUND, "KH Chéo ĐV", null,
                [new ProcurementLineItem(cats![0].Id, "PC", 1, 10_000_000m)])))).StatusCode);

        var plan = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/procurement-plans", tdvCntt.AccessToken,
            new CreateProcurementPlanRequest(2027, kCntt.Id, BudgetSource.CAREER_DEV_FUND, "KH CNTT F009", null,
                [new ProcurementLineItem(cats[0].Id, "PC", 1, 10_000_000m)]))))
            .Content.ReadFromJsonAsync<ProcurementPlanDto>(JsonOpts))!;

        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/procurement-plans/{plan.Id}", labCoord.AccessToken,
            new UpdateProcurementPlanRequest(2027, BudgetSource.CAREER_DEV_FUND, "Sửa chéo ĐV", null,
                [new ProcurementLineItem(cats[0].Id, "PC", 1, 10_000_000m)])))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/procurement-plans/{plan.Id}", labCoord.AccessToken))).StatusCode);

        // STAFF & AUDITOR cannot reject or advance procurement plan (403)
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/procurement-plans/{plan.Id}/advance?decision=REJECT", staff.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/procurement-plans/{plan.Id}/advance?decision=APPROVE", staff.AccessToken))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/procurement-plans/{plan.Id}/advance?decision=REJECT", auditor.AccessToken))).StatusCode);

        // Invalid decision string rejected (400)
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/procurement-plans/{plan.Id}/advance?decision=UNKNOWN", admin.AccessToken))).StatusCode);

        // Full 3-step approval: HT&CNTT -> Finance -> Rector
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/procurement-plans/{plan.Id}/advance?decision=APPROVE", admin.AccessToken))).EnsureSuccessStatusCode();
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/procurement-plans/{plan.Id}/advance?decision=APPROVE", finance.AccessToken))).EnsureSuccessStatusCode();
        var finalPlanResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/procurement-plans/{plan.Id}/advance?decision=APPROVE", rector.AccessToken));
        finalPlanResp.EnsureSuccessStatusCode();
        var approvedPlan = await finalPlanResp.Content.ReadFromJsonAsync<ProcurementPlanDto>(JsonOpts);
        Assert.Equal(WorkflowStatus.APPROVED, approvedPlan!.Status);

        // Cannot reject an APPROVED plan (422)
        var rejectApproved = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/procurement-plans/{plan.Id}/advance?decision=REJECT", rector.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejectApproved.StatusCode);
    }

    [Fact]
    public async Task F012_AssetCatalogGuards_NaturalResourceNoPendingValuation_UpdateAndTerminalReval()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var finance = await LoginAsAsync("TC001");
        var rector = await LoginAsAsync("HT001");

        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var landModel = models!.First(m => m.AssetClass == AssetClass.NATURAL_RESOURCE);
        var pcModel = models!.First(m => m.Code == "MOD_PC_DELL");

        // NATURAL_RESOURCE single create with 0 cost must NOT flag IsPendingAccountingValuation
        var singleLand = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("NTU-LAND-F012", "Đất cơ sở test F012", landModel.Id,
                FundingSource.STATE_ASSIGNED, UsagePurpose.DIRECT_MISSION, null, 0m, null,
                null, null, false, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        Assert.True(singleLand.IsPhysicalInventoryOnly);
        Assert.False(singleLand.IsPendingAccountingValuation);

        // NATURAL_RESOURCE batch create with 0 price must NOT flag IsPendingAccountingValuation
        var batchLand = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets/batch", admin.AccessToken,
            new CreateAssetBatchRequest("LAND-BATCH-F012", "Lô đất test F012", landModel.Id, 1, "VT-LAND", 2026,
                FundingSource.STATE_ASSIGNED, UsagePurpose.DIRECT_MISSION, null, 0m, null, false, false, false, null))))
            .Content.ReadFromJsonAsync<CreateAssetBatchResult>(JsonOpts))!;
        Assert.True(batchLand.Assets[0].IsPhysicalInventoryOnly);
        Assert.False(batchLand.Assets[0].IsPendingAccountingValuation);

        // UpdateAsset blocks blank name (400)
        var blankName = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/assets/{singleLand.Id}", admin.AccessToken,
            new UpdateAssetRequest("   ", UsagePurpose.DIRECT_MISSION, null, null, false, null, null)));
        Assert.Equal(HttpStatusCode.BadRequest, blankName.StatusCode);

        // UpdateAsset locks UsagePurpose when IsUnderLeaseOrJv == true (422)
        var leasedAsset = assets!.First(a => a.IsUnderLeaseOrJv);
        var unlockPurpose = await _client.SendAsync(AuthReq(HttpMethod.Put, $"/api/assets/{leasedAsset.Id}", admin.AccessToken,
            new UpdateAssetRequest(leasedAsset.Name, UsagePurpose.DIRECT_MISSION, leasedAsset.InsurancePolicyNo, leasedAsset.InsuranceExpiry, false, null, null)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, unlockPurpose.StatusCode);

        // RevalueAsset blocks terminal status (LIQUIDATED) (422)
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);
        var termAsset = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-TERM-F012", pcModel.Id,
            units!.First(u => u.Code == "K_KT").Id, locs!.First(l => l.Code == "G3_301").Id);

        var disp = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", admin.AccessToken,
            new CreateDisposalRequest(termAsset.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "Thanh lý F012"))))
            .Content.ReadFromJsonAsync<DisposalRequestDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/approve", rector.AccessToken,
            new ApproveDisposalRequest("QD-F012")))).EnsureSuccessStatusCode();
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(1_000_000m, 0m, false, null, null, null)))).EnsureSuccessStatusCode();

        var revalTerm = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{termAsset.Id}/revaluations", finance.AccessToken,
            new CreateRevaluationRequest(RevaluationReason.UPGRADE_EXPANSION, 20_000_000m, "QD-DGL-TERM", "Không hợp lệ")));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, revalTerm.StatusCode);
    }

    [Fact]
    public async Task F015_BulkMinuteAndDisposalValidation_EnforcesScopeLastItemAndDuplicateSalvage()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var rector = await LoginAsAsync("HT001");

        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);

        var pcModelId = models!.First(m => m.Code == "MOD_PC_DELL").Id;
        var kCntt = units!.First(u => u.Code == "K_CNTT");
        var kKt = units!.First(u => u.Code == "K_KT");
        var locCntt = locs!.First(l => l.Code == "G8_301");
        var locKt = locs!.First(l => l.Code == "G3_301");

        var a1 = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F015-A1", pcModelId, kCntt.Id, locCntt.Id);
        var a2 = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F015-A2", pcModelId, kCntt.Id, locCntt.Id);
        var aOther = await CreateAndAllocateAssetAsync(admin.AccessToken, "NTU-F015-KT", pcModelId, kKt.Id, locKt.Id);

        // Bulk minute with 2 items in K_CNTT
        var minute = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers/bulk-minute", admin.AccessToken,
            new CreateBulkTransferMinuteRequest("BB-F015-01", null, kCntt.Id, locCntt.Id, null, false, "Kiểm thử F015", [a1.Id, a2.Id]))))
            .Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;

        // AddMinuteItems rejects asset from another unit (422)
        var wrongUnitAdd = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{minute.Id}/items", admin.AccessToken,
            new AddTransferMinuteItemsRequest([aOther.Id], null, null)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, wrongUnitAdd.StatusCode);

        // AddMinuteItems rejects INTER_UNIT transfer (422)
        var interTr = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers", admin.AccessToken,
            new CreateTransferRequest(aOther.Id, TransferScope.INTER_UNIT, kCntt.Id, null, null, "Liên đơn vị F015"))))
            .Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;
        var interAdd = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{interTr.Id}/items", admin.AccessToken,
            new AddTransferMinuteItemsRequest([a1.Id], null, null)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, interAdd.StatusCode);

        // RemoveMinuteItem: removing first item succeeds, then removing the last remaining item is blocked (422)
        var firstItem = minute.Items!.First(i => i.AssetId == minute.AssetId);
        var rem1 = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/transfers/{minute.Id}/items/{firstItem.Id}", admin.AccessToken));
        rem1.EnsureSuccessStatusCode();
        var afterRem1 = (await rem1.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts))!;
        Assert.Equal(1, afterRem1.ItemCount);

        var lastItem = afterRem1.Items!.Single();
        var remLast = await _client.SendAsync(AuthReq(HttpMethod.Delete, $"/api/transfers/{minute.Id}/items/{lastItem.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, remLast.StatusCode);

        // CompleteDisposal: negative amounts rejected (400) & duplicate salvage code rejected (409)
        var disp = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", admin.AccessToken,
            new CreateDisposalRequest(aOther.Id, DisposalMethod.DEMOLISH_DESTROY, DestroyTechnique.NONE, "Phá dỡ F015"))))
            .Content.ReadFromJsonAsync<DisposalRequestDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/approve", rector.AccessToken,
            new ApproveDisposalRequest("QD-F015")))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(-100m, 0m, false, null, null, null)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(0m, -50m, false, null, null, null)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(0m, 0m, true, "TH-NEG", "Vật tư", -1m)))).StatusCode);

        // Duplicate salvage code against existing asset NTU-IT-2026-001 -> 409 Conflict
        var dupSalvage = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(0m, 0m, true, "NTU-IT-2026-001", "Trùng mã", 1_000_000m)));
        Assert.Equal(HttpStatusCode.Conflict, dupSalvage.StatusCode);
    }

    [Fact]
    public async Task F016_InventoryGuards_FinanceConfirmerValidity_AndLicenseAssignmentValidation()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var finance = await LoginAsAsync("TC001");

        // GET /api/consumables/finance-confirmers works for FINANCE_STAFF (TC001)
        var fcResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/consumables/finance-confirmers", finance.AccessToken));
        fcResp.EnsureSuccessStatusCode();
        var confirmers = await fcResp.Content.ReadFromJsonAsync<List<AssignableUserDto>>(JsonOpts);
        Assert.Contains(confirmers!, c => c.EmployeeCode == "TC001");

        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var ptc = units!.First(u => u.Code == "P_TC");

        // Create an inactive Finance user and an expired-role Finance user
        var inactFin = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/users", admin.AccessToken,
            new CreateUserRequest("TC_INACT", "Kế toán bị khóa", "tc.inact@ntu.edu.vn", ptc.Id, "Ntu@202699", false,
                [new RoleAssignmentInput(SystemRole.FINANCE_STAFF)]))))
            .Content.ReadFromJsonAsync<CreateUserResult>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Patch, $"/api/admin/users/{inactFin.User.Id}/status", admin.AccessToken,
            new ToggleUserStatusRequest(false)))).EnsureSuccessStatusCode();

        var expFin = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/admin/users", admin.AccessToken,
            new CreateUserRequest("TC_EXP", "Kế toán hết hạn", "tc.exp@ntu.edu.vn", ptc.Id, "Ntu@202699", false,
                [new RoleAssignmentInput(SystemRole.FINANCE_STAFF, DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow.AddDays(-1))]))))
            .Content.ReadFromJsonAsync<CreateUserResult>(JsonOpts))!;

        var batches = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/consumables", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<ConsumableBatchDto>>(JsonOpts);
        var expiredBatch = batches!.First(b => b.BatchCode == "VTH-LAB-EXP01");

        // Both inactive & expired Finance confirmers must be rejected (422)
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/consumables/{expiredBatch.Id}/dispose-expired", finance.AccessToken,
            new DisposeExpiredConsumableRequest(1, "Hủy với TC bị khóa", inactFin.User.Id)))).StatusCode);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/consumables/{expiredBatch.Id}/dispose-expired", finance.AccessToken,
            new DisposeExpiredConsumableRequest(1, "Hủy với TC hết hạn", expFin.User.Id)))).StatusCode);

        // AssignLicenseSeat: missing AssetId/UserId (404) & duplicate assignment (409)
        var licenses = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/licenses", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<SoftwareLicenseDto>>(JsonOpts);
        var lic = licenses!.First(l => l.Code == "SW-MATLAB-2026");

        var assets = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts);
        var targetAsset = assets!.First(a => a.AssetCode == "NTU-IT-2026-001");

        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/licenses/{lic.Id}/assign", admin.AccessToken,
            new AssignLicenseRequest(Guid.NewGuid(), null)))).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/licenses/{lic.Id}/assign", admin.AccessToken,
            new AssignLicenseRequest(null, Guid.NewGuid())))).StatusCode);

        var okAssign = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/licenses/{lic.Id}/assign", admin.AccessToken,
            new AssignLicenseRequest(targetAsset.Id, null)));
        okAssign.EnsureSuccessStatusCode();

        var dupAssign = await _client.SendAsync(AuthReq(HttpMethod.Post,
            $"/api/licenses/{lic.Id}/assign", admin.AccessToken,
            new AssignLicenseRequest(targetAsset.Id, null)));
        Assert.Equal(HttpStatusCode.Conflict, dupAssign.StatusCode);
    }
}
