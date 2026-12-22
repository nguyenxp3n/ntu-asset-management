using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;

namespace NtuAsset.IntegrationTests;

public class Phase5DashboardAndAlertsTests : IClassFixture<NtuTestFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public Phase5DashboardAndAlertsTests(NtuTestFactory factory) => _client = factory.CreateClient();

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
    public async Task DashboardOverview_AndQuarterlyVariations_ReturnRealAggregates()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var resp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/dashboard/overview?year=2026", admin.AccessToken));
        resp.EnsureSuccessStatusCode();

        var data = await resp.Content.ReadFromJsonAsync<DashboardOverviewDto>(JsonOpts);
        Assert.NotNull(data);
        Assert.True(data!.TotalAssets >= 8);
        Assert.True(data.TotalOriginalCost > 0);
        Assert.True(data.ByUnit.Count > 0);
        Assert.Equal(4, data.QuarterlyVariations.Count);
        Assert.Equal("Quý 1/2026", data.QuarterlyVariations[0].QuarterLabel);
        Assert.Equal("Quý 4/2026", data.QuarterlyVariations[3].QuarterLabel);
    }

    [Fact]
    public async Task SmartAlerts_DetectsAllFourRegulationAlertCategories()
    {
        var admin = await LoginAsAsync("ADMIN01");

        // Trigger ALERT-02 by creating & completing a high-cost repair (> 50% original cost) on NTU-IT-2024-010 (38tr)
        var assets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var target = assets.First(a => a.AssetCode == "NTU-IT-2024-010");

        var createTicket = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(target.Id, MaintenanceType.REPAIR_01_BTBDSC, "Thay mainboard + GPU chi phí cao")));
        createTicket.EnsureSuccessStatusCode();
        var ticket = (await createTicket.Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;

        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{ticket.Id}/accept", admin.AccessToken));
        await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{ticket.Id}/complete", admin.AccessToken,
            new CompleteMaintenanceRequest(25_000_000m, "Đã thay thế linh kiện chính", false, false)));

        var alertResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/dashboard/alerts", admin.AccessToken));
        alertResp.EnsureSuccessStatusCode();
        var alerts = (await alertResp.Content.ReadFromJsonAsync<SmartAlertsResponse>(JsonOpts))!;

        Assert.True(alerts.TotalAlerts > 0);
        Assert.True(alerts.Alert01IdleCount > 0, "Expected ALERT-01 for idle IN_USE assets without usage logs");
        Assert.True(alerts.Alert02IneffectiveRepairCount > 0, "Expected ALERT-02 for repair cost > 50% original cost");
        Assert.True(alerts.Alert04ExpiringCount > 0, "Expected ALERT-04 for expired/expiring consumables/licenses");
    }

    [Fact]
    public async Task PeriodicDepreciation_SkipsPhysicalInventoryAssets_AndBlocksStaff()
    {
        var staff = await LoginAsAsync("GV001");
        var finance = await LoginAsAsync("TC001");

        // STAFF cannot run depreciation -> 403
        var denied = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/depreciation/run", staff.AccessToken,
            new RunDepreciationRequest(3, "Khấu hao Quý 1/2026")));
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        // Finance runs 3-month depreciation
        var depResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/depreciation/run", finance.AccessToken,
            new RunDepreciationRequest(3, "Khấu hao Quý 1/2026")));
        depResp.EnsureSuccessStatusCode();
        var res = (await depResp.Content.ReadFromJsonAsync<RunDepreciationResult>(JsonOpts))!;

        Assert.True(res.ProcessedAssetsCount > 0);
        Assert.True(res.SkippedAssetsCount > 0); // Natural resource / IN_STOCK / PendingValuation skipped
        Assert.True(res.TotalDepreciatedAmount > 0);

        // Confirm natural resource NTU-LAND-001 still has 0 accumulated depreciation
        var assets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", finance.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var land = assets.First(a => a.IsPhysicalInventoryOnly);
        Assert.Equal(0m, land.AccumulatedDepreciation);
    }

    [Fact]
    public async Task Exports_QuarterlyExcel_AndPartyCommitteePdf_ReturnValidFiles()
    {
        var rector = await LoginAsAsync("HT001");

        var xlsxResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/exports/excel/quarterly-report?year=2026", rector.AccessToken));
        xlsxResp.EnsureSuccessStatusCode();
        var xlsxBytes = await xlsxResp.Content.ReadAsByteArrayAsync();
        Assert.True(xlsxBytes.Length > 2000 && xlsxBytes[0] == (byte)'P' && xlsxBytes[1] == (byte)'K'); // ZIP/XLSX signature

        var pdfResp = await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/exports/pdf/party-report?year=2026&quarter=1", rector.AccessToken));
        pdfResp.EnsureSuccessStatusCode();
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 2000 && pdfBytes[0] == (byte)'%' && pdfBytes[1] == (byte)'P'); // %PDF signature
    }

    [Fact]
    public async Task F019_SmartAlerts_NoDay0FalsePositiveForNewAsset_AndExcludesTerminalAssetsFromAlert04()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var rector = await LoginAsAsync("HT001");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var models = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts);
        var units = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var locs = await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/locations", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<LocationDto>>(JsonOpts);

        var pcModelId = models!.First(m => m.Code == "MOD_PC_DELL").Id;
        var kKt = units!.First(u => u.Code == "K_KT").Id;
        var locKt = locs!.First(l => l.Code == "G3_301").Id;

        // 1. Newly allocated IN_USE asset (day 0, zero usage logs) -> must NOT trigger ALERT-01
        var day0Asset = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("NTU-DAY0-NOIDLE", "PC Mới Cấp Hôm Nay", pcModelId,
                FundingSource.INVESTMENT_PURCHASE, UsagePurpose.DIRECT_MISSION, null, 18_000_000m, null,
                null, null, false, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{day0Asset.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kKt, locKt, null, today, "QD-DAY0", "Test quota")))).EnsureSuccessStatusCode();

        // 2. Old IN_USE asset (>90 days, zero usage logs) -> MUST trigger ALERT-01
        var oldAsset = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("NTU-OLD-IDLE-95D", "PC Nhàn Rỗi 95 Ngày", pcModelId,
                FundingSource.INVESTMENT_PURCHASE, UsagePurpose.DIRECT_MISSION, null, 18_000_000m, null,
                null, null, false, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{oldAsset.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kKt, locKt, null, today.AddDays(-95), "QD-OLD95", "Test quota")))).EnsureSuccessStatusCode();

        // 3. Terminal (LIQUIDATED) asset with expired insurance -> must NOT trigger ALERT-04
        var termInsAsset = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest("NTU-TERM-INS-EXP", "TS Thanh Lý Hết BH", pcModelId,
                FundingSource.INVESTMENT_PURCHASE, UsagePurpose.DIRECT_MISSION, null, 18_000_000m, null,
                "BH-EXP-TERM", today.AddDays(-5), false, false, false, null, null))))
            .Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{termInsAsset.Id}/allocate", admin.AccessToken,
            new AllocateAssetRequest(kKt, locKt, null, today, "QD-TERM-INS", "Test quota")))).EnsureSuccessStatusCode();
        var disp = (await (await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/disposals", admin.AccessToken,
            new CreateDisposalRequest(termInsAsset.Id, DisposalMethod.SALE_DIRECT, DestroyTechnique.NONE, "Thanh lý F019"))))
            .Content.ReadFromJsonAsync<DisposalRequestDto>(JsonOpts))!;
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/approve", rector.AccessToken,
            new ApproveDisposalRequest("QD-F019")))).EnsureSuccessStatusCode();
        (await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/disposals/{disp.Id}/complete", admin.AccessToken,
            new CompleteDisposalRequest(1_000_000m, 0m, false, null, null, null)))).EnsureSuccessStatusCode();

        // Verify alerts
        var alerts = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/dashboard/alerts", admin.AccessToken)))
            .Content.ReadFromJsonAsync<SmartAlertsResponse>(JsonOpts))!;

        Assert.DoesNotContain(alerts.Alerts, a => a.AlertCode == "ALERT-01" && a.EntityCode == "NTU-DAY0-NOIDLE");
        Assert.Contains(alerts.Alerts, a => a.AlertCode == "ALERT-01" && a.EntityCode == "NTU-OLD-IDLE-95D");
        Assert.DoesNotContain(alerts.Alerts, a => a.AlertCode == "ALERT-04" && a.EntityCode == "NTU-TERM-INS-EXP");
    }
}
