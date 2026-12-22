using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ClosedXML.Excel;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;

namespace NtuAsset.IntegrationTests;

public class NtuQltsUpgradesTests : IClassFixture<NtuTestFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public NtuQltsUpgradesTests(NtuTestFactory factory) => _client = factory.CreateClient();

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
    public async Task ItemA_D_BatchCreation_Filters_Pagination_AndDualExcelExports()
    {
        var admin = await LoginAsAsync("ADMIN01");

        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        Assert.NotNull(models);
        var model = models!.First();

        // Create a batch of 6 assets -> auto-generates COMP-2026-0099.01 .. .06
        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets/batch", admin.AccessToken,
            new CreateAssetBatchRequest(
                BatchCode: "COMP-2026-0099",
                Name: "Máy tính để bàn DELL OptiPlex 7020",
                ModelId: model.Id,
                Quantity: 6,
                ReceiptVoucherNo: "KHTC-TEST-99",
                PurchaseYear: 2026,
                FundingSource: FundingSource.INVESTMENT_PURCHASE,
                UsagePurpose: UsagePurpose.DIRECT_MISSION,
                WarehouseLocationId: null,
                UnitPrice: 18_500_000m,
                DepreciationRate: 20m,
                IsStateSecret: false,
                IsPhysicalInventoryOnly: false,
                IsPendingAccountingValuation: false,
                CustomSpecsJson: null)));

        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var batchRes = await createResp.Content.ReadFromJsonAsync<CreateAssetBatchResult>(JsonOpts);
        Assert.NotNull(batchRes);
        Assert.Equal("COMP-2026-0099", batchRes!.BatchCode);
        Assert.Equal(6, batchRes.CreatedCount);
        Assert.Equal("COMP-2026-0099.01", batchRes.FirstAssetCode);
        Assert.Equal("COMP-2026-0099.06", batchRes.LastAssetCode);
        Assert.Equal(6, batchRes.Assets.Count);

        // Tab "Tài sản đơn vị (theo lô)"
        var batchesResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            "/api/assets/batches?receiptVoucherNo=KHTC-TEST-99&purchaseYear=2026&page=1&pageSize=15",
            admin.AccessToken));
        batchesResp.EnsureSuccessStatusCode();
        var batchesPage = await batchesResp.Content.ReadFromJsonAsync<PagedAssetsResponse<AssetBatchSummaryDto>>(JsonOpts);
        Assert.NotNull(batchesPage);
        Assert.Equal(1, batchesPage!.TotalCount);
        Assert.Equal(6, batchesPage.Items[0].QuantityInUnit);
        Assert.Equal(6, batchesPage.Items[0].TotalQuantityInBatch);
        Assert.Contains("KHTC-TEST-99", batchesPage.AvailableReceiptVouchers);
        Assert.Contains(2026, batchesPage.AvailablePurchaseYears);

        // Tab "Tài sản theo mã (theo phiên bản)" with paging (min pageSize=5) & sorting
        var pagedResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            "/api/assets/paged?batchCode=COMP-2026-0099&sortBy=code&sortDir=asc&page=1&pageSize=5",
            admin.AccessToken));
        pagedResp.EnsureSuccessStatusCode();
        var paged = await pagedResp.Content.ReadFromJsonAsync<PagedAssetsResponse<AssetDto>>(JsonOpts);
        Assert.NotNull(paged);
        Assert.Equal(6, paged!.TotalCount);
        Assert.Equal(2, paged.TotalPages);
        Assert.Equal(5, paged.Items.Count);
        Assert.Equal("COMP-2026-0099.01", paged.Items[0].AssetCode);
        Assert.Equal("COMP-2026-0099.05", paged.Items[4].AssetCode);

        var page2Resp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            "/api/assets/paged?batchCode=COMP-2026-0099&sortBy=code&sortDir=asc&page=2&pageSize=5",
            admin.AccessToken));
        page2Resp.EnsureSuccessStatusCode();
        var page2 = await page2Resp.Content.ReadFromJsonAsync<PagedAssetsResponse<AssetDto>>(JsonOpts);
        Assert.Single(page2!.Items);
        Assert.Equal("COMP-2026-0099.06", page2.Items[0].AssetCode);

        // Dual Excel exports must return valid XLSX (ZIP magic bytes 'PK')
        var summaryXlsxResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            "/api/assets/export/summary-excel?receiptVoucherNo=KHTC-TEST-99", admin.AccessToken));
        summaryXlsxResp.EnsureSuccessStatusCode();
        var summaryBytes = await summaryXlsxResp.Content.ReadAsByteArrayAsync();
        Assert.True(summaryBytes.Length > 1000 && summaryBytes[0] == (byte)'P' && summaryBytes[1] == (byte)'K');

        var listXlsxResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            "/api/assets/export/list-excel?batchCode=COMP-2026-0099", admin.AccessToken));
        listXlsxResp.EnsureSuccessStatusCode();
        var listBytes = await listXlsxResp.Content.ReadAsByteArrayAsync();
        Assert.True(listBytes.Length > 1000 && listBytes[0] == (byte)'P' && listBytes[1] == (byte)'K');
    }

    [Fact]
    public async Task ItemB_BulkTransferMinute_AddItem_LockBlocksMutation_UnitManagers_SignedUpload()
    {
        var admin = await LoginAsAsync("ADMIN01");

        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var locations = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);
        Assert.NotNull(models);
        Assert.NotNull(locations);

        // Create a deterministic batch of 5 IN_STOCK transferable assets belonging to one unit
        var batchResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets/batch", admin.AccessToken,
            new CreateAssetBatchRequest(
                BatchCode: "DCNB-2026-TEST",
                Name: "Thiết bị điều chuyển nội bộ",
                ModelId: models!.First().Id,
                Quantity: 5,
                ReceiptVoucherNo: "KHTC-DCNB",
                PurchaseYear: 2026,
                FundingSource: FundingSource.INVESTMENT_PURCHASE,
                UsagePurpose: UsagePurpose.DIRECT_MISSION,
                WarehouseLocationId: null,
                UnitPrice: 10_000_000m,
                DepreciationRate: 20m,
                IsStateSecret: false,
                IsPhysicalInventoryOnly: false,
                IsPendingAccountingValuation: false,
                CustomSpecsJson: null)));
        Assert.Equal(HttpStatusCode.Created, batchResp.StatusCode);
        var createdBatch = (await batchResp.Content.ReadFromJsonAsync<CreateAssetBatchResult>(JsonOpts))!;
        var unitId = createdBatch.Assets[0].ManagingUnitId;
        var targetLoc = locations!.FirstOrDefault(l => l.UnitId == unitId)?.Id ?? locations!.First().Id;

        // Allocate the 5 batch assets so they transition IN_STOCK -> IN_USE (required by EnsureTransferable)
        foreach (var a in createdBatch.Assets)
        {
            var allocResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{a.Id}/allocate", admin.AccessToken,
                new AllocateAssetRequest(unitId, targetLoc, null, new DateOnly(2026, 12, 1), "QD-CAP-TEST", null)));
            allocResp.EnsureSuccessStatusCode();
        }

        var picked = createdBatch.Assets.Take(3).Select(a => a.Id).ToList();
        var extra = createdBatch.Assets[3].Id;
        var fifth = createdBatch.Assets[4].Id;

        // Create bulk transfer minute with 3 assets
        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/transfers/bulk-minute", admin.AccessToken,
            new CreateBulkTransferMinuteRequest(
                RequestNo: "BB-DCNB-TEST-01",
                MinuteDate: new DateOnly(2026, 12, 19),
                ToUnitId: unitId,
                ToLocationId: targetLoc,
                ToAssignedUserId: null,
                IsUserAssignment: false,
                Reason: "Điều chuyển nội bộ phục vụ phòng thực hành",
                AssetIds: picked)));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var minute = await createResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts);
        Assert.NotNull(minute);
        Assert.Equal("BB-DCNB-TEST-01", minute!.RequestNo);
        Assert.Equal(3, minute.ItemCount);
        Assert.False(minute.IsLocked);
        Assert.Equal(3, minute.Items!.Count);

        // Add 1 more asset while unlocked
        var addResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{minute.Id}/items", admin.AccessToken,
            new AddTransferMinuteItemsRequest([extra], targetLoc, null)));
        addResp.EnsureSuccessStatusCode();
        var updated = await addResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts);
        Assert.Equal(4, updated!.ItemCount);

        // Upload signed minute PDF
        using var form = new MultipartFormDataContent();
        var pdfBytes = System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n%test signed minute\n");
        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fileContent, "file", "bien-ban-ky.pdf");
        var uploadReq = new HttpRequestMessage(HttpMethod.Post, $"/api/transfers/{minute.Id}/signed-minute")
        {
            Content = form
        };
        uploadReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin.AccessToken);
        var uploadResp = await _client.SendAsync(uploadReq);
        uploadResp.EnsureSuccessStatusCode();
        var withFile = await uploadResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts);
        Assert.Equal("bien-ban-ky.pdf", withFile!.SignedMinuteFileName);

        // Download signed minute PDF
        var dlResp = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/transfers/{minute.Id}/signed-minute", admin.AccessToken));
        dlResp.EnsureSuccessStatusCode();
        var dlBytes = await dlResp.Content.ReadAsByteArrayAsync();
        Assert.Equal(pdfBytes, dlBytes);

        // Lock minute -> adding/removing items must return 422 MINUTE_LOCKED
        var lockResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{minute.Id}/lock?locked=true", admin.AccessToken));
        lockResp.EnsureSuccessStatusCode();
        var locked = await lockResp.Content.ReadFromJsonAsync<TransferRequestDto>(JsonOpts);
        Assert.True(locked!.IsLocked);

        var blockedResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/transfers/{minute.Id}/items", admin.AccessToken,
            new AddTransferMinuteItemsRequest([fifth], targetLoc, null)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedResp.StatusCode);
        var blockedBody = await blockedResp.Content.ReadAsStringAsync();
        Assert.Contains("MINUTE_LOCKED", blockedBody);

        // Unit asset managers (i) button endpoint
        var mgrResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/transfers/unit-managers", admin.AccessToken));
        mgrResp.EnsureSuccessStatusCode();
        var managers = await mgrResp.Content.ReadFromJsonAsync<List<UnitAssetManagerDto>>(JsonOpts);
        Assert.NotNull(managers);
        Assert.NotEmpty(managers!);

        // Assignable users endpoint works for non-admin UNIT_MANAGER (scoped to their unit)
        var tdv = await LoginAsAsync("TDV_CNTT");
        var assignResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/transfers/assignable-users", tdv.AccessToken));
        assignResp.EnsureSuccessStatusCode();
        var assignable = await assignResp.Content.ReadFromJsonAsync<List<AssignableUserDto>>(JsonOpts);
        Assert.NotNull(assignable);
        Assert.NotEmpty(assignable!);
        Assert.All(assignable!, u => Assert.Equal(tdv.User.UnitId, u.UnitId));
    }

    [Fact]
    public async Task ItemC_BulkAuditUpdate_MarksMatchedAndBrokenWithNotes()
    {
        var admin = await LoginAsAsync("ADMIN01");

        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Kiểm kê hàng loạt T12/2026", AuditSessionType.ADHOC,
                new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.FromHours(7)), null)));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var session = await createResp.Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts);
        Assert.NotNull(session);
        Assert.True(session!.Items.Count >= 4);

        var matchIds = session.Items.Take(2).Select(i => i.Id).ToList();
        var brokenIds = session.Items.Skip(2).Take(2).Select(i => i.Id).ToList();

        // Bulk mark 2 rows as MATCHED ("Có")
        var r1 = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/bulk-update", admin.AccessToken,
            new BulkUpdateAuditItemsRequest(matchIds, AuditResult.MATCHED, "Kiểm kê thực tế đầy đủ")));
        r1.EnsureSuccessStatusCode();
        var res1 = await r1.Content.ReadFromJsonAsync<BulkUpdateAuditItemsResult>(JsonOpts);
        Assert.Equal(2, res1!.UpdatedCount);
        Assert.Equal(2, res1.Detail.Summary.MatchedCount);
        Assert.All(res1.Detail.Items.Where(i => matchIds.Contains(i.Id)), i =>
        {
            Assert.Equal(AuditResult.MATCHED, i.Result);
            Assert.Equal("Kiểm kê thực tế đầy đủ", i.Note);
        });

        // Bulk mark 2 rows as BROKEN ("Hư hỏng")
        var r2 = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/bulk-update", admin.AccessToken,
            new BulkUpdateAuditItemsRequest(brokenIds, AuditResult.BROKEN, "Hỏng nguồn, chờ sửa")));
        r2.EnsureSuccessStatusCode();
        var res2 = await r2.Content.ReadFromJsonAsync<BulkUpdateAuditItemsResult>(JsonOpts);
        Assert.Equal(2, res2!.UpdatedCount);
        Assert.Equal(2, res2.Detail.Summary.BrokenCount);
        Assert.All(res2.Detail.Items.Where(i => brokenIds.Contains(i.Id)), i =>
        {
            Assert.Equal(AuditResult.BROKEN, i.Result);
            Assert.Equal("Hỏng nguồn, chờ sửa", i.Note);
        });

        // Export audit report Excel for Phòng KHTC (valid XLSX magic bytes 'PK')
        var xlsxResp = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/audit-sessions/{session.Summary.Id}/excel", admin.AccessToken));
        xlsxResp.EnsureSuccessStatusCode();
        var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.True(xlsxBytes.Length > 1000 && xlsxBytes[0] == (byte)'P' && xlsxBytes[1] == (byte)'K');
    }

    [Fact]
    public async Task SsoEndpoints_ExposeSafeConfig_AndReturn503UntilConfigured()
    {
        var cfgResp = await _client.GetAsync("/api/auth/sso/config");
        cfgResp.EnsureSuccessStatusCode();
        var cfg = await cfgResp.Content.ReadFromJsonAsync<SsoConfigDto>(JsonOpts);
        Assert.NotNull(cfg);
        Assert.False(cfg!.Enabled);
        Assert.Equal("@ntu.edu.vn", cfg.AllowedEmailDomain);

        var cbResp = await _client.PostAsJsonAsync("/api/auth/sso/callback", new SsoCallbackRequest("dummy-token"));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, cbResp.StatusCode);
        var body = await cbResp.Content.ReadAsStringAsync();
        Assert.Contains("SSO_NOT_CONFIGURED", body);
    }

    [Fact]
    public async Task F011_ExportExcel_ReturnsAllRowsBeyond200()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var modelId = models!.First().Id;

        const int totalBatches = 205;
        for (var i = 1; i <= totalBatches; i++)
        {
            var resp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets/batch", admin.AccessToken,
                new CreateAssetBatchRequest(
                    BatchCode: $"EXP200-{i:D3}",
                    Name: $"Thiết bị xuất Excel #{i:D3}",
                    ModelId: modelId,
                    Quantity: 1,
                    ReceiptVoucherNo: "KHTC-OVER200",
                    PurchaseYear: 2026,
                    FundingSource: FundingSource.INVESTMENT_PURCHASE,
                    UsagePurpose: UsagePurpose.DIRECT_MISSION,
                    WarehouseLocationId: null,
                    UnitPrice: 1_000_000m,
                    DepreciationRate: 20m,
                    IsStateSecret: false,
                    IsPhysicalInventoryOnly: false,
                    IsPendingAccountingValuation: false,
                    CustomSpecsJson: null)));
            Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        }

        // Summary Excel must contain all 205 batch rows (rows 5..209 + total row at 210)
        var sumResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            "/api/assets/export/summary-excel?receiptVoucherNo=KHTC-OVER200", admin.AccessToken));
        sumResp.EnsureSuccessStatusCode();
        using (var sumStream = new MemoryStream(await sumResp.Content.ReadAsByteArrayAsync()))
        using (var sumWb = new XLWorkbook(sumStream))
        {
            var ws = sumWb.Worksheet(1);
            var lastRow = ws.LastRowUsed()!.RowNumber();
            Assert.Equal("TỔNG CỘNG", ws.Cell(lastRow, 1).GetString());
            Assert.Equal(totalBatches, lastRow - 5);
        }

        // List Excel must contain all 205 asset rows (rows 5..209)
        var listResp = await _client.SendAsync(AuthReq(HttpMethod.Get,
            "/api/assets/export/list-excel?receiptVoucherNo=KHTC-OVER200", admin.AccessToken));
        listResp.EnsureSuccessStatusCode();
        using (var listStream = new MemoryStream(await listResp.Content.ReadAsByteArrayAsync()))
        using (var listWb = new XLWorkbook(listStream))
        {
            var ws = listWb.Worksheet(1);
            var dataRows = ws.LastRowUsed()!.RowNumber() - 4;
            Assert.Equal(totalBatches, dataRows);
        }
    }
}
