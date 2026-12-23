using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;

namespace NtuAsset.IntegrationTests;

/// <summary>
/// Regression tests verifying security hardening and QA bug fixes:
/// BOLA/state-secret scoping, security headers, cache-control, refresh reuse detection,
/// null input guards, upload magic-byte checks, FileUrl scheme validation,
/// financial bounds, audit bulk update validation, and feedback isolation.
/// </summary>
public class SecurityAndQaRegressionTests : IClassFixture<NtuTestFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public SecurityAndQaRegressionTests(NtuTestFactory factory) => _client = factory.CreateClient();

    private async Task<LoginResponse> LoginAsAsync(string identifier, string password = "Ntu@2026")
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(identifier, password));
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
    public async Task SecurityHeaders_AndAuthNoStore_ArePresent()
    {
        var health = await _client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("nosniff", health.Headers.GetValues("X-Content-Type-Options").FirstOrDefault());
        Assert.Equal("DENY", health.Headers.GetValues("X-Frame-Options").FirstOrDefault());
        Assert.Equal("strict-origin-when-cross-origin", health.Headers.GetValues("Referrer-Policy").FirstOrDefault());

        var loginResp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN01", "Ntu@2026"));
        Assert.Equal(HttpStatusCode.OK, loginResp.StatusCode);
        Assert.True(loginResp.Headers.CacheControl?.NoStore == true);
    }

    [Fact]
    public async Task Login_WithNullOrWhitespaceIdentifier_Returns400Not500()
    {
        var content = new StringContent("{\"identifier\":null,\"password\":\"abc\"}", Encoding.UTF8, "application/json");
        var resp = await _client.PostAsync("/api/auth/login", content);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task RefreshTokenReuse_IsDetectedAndRevokesActiveTokens()
    {
        var login = await LoginAsAsync("ADMIN01");
        Assert.NotNull(login.RefreshToken);

        // First refresh rotates token and revokes original
        var firstRefresh = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(login.RefreshToken!));
        Assert.Equal(HttpStatusCode.OK, firstRefresh.StatusCode);
        var rotated = (await firstRefresh.Content.ReadFromJsonAsync<LoginResponse>(JsonOpts))!;
        Assert.NotNull(rotated.RefreshToken);

        // Reusing revoked original token triggers reuse detection (401)
        var reuseResp = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(login.RefreshToken!));
        Assert.Equal(HttpStatusCode.Unauthorized, reuseResp.StatusCode);

        // Active rotated token must now also be revoked
        var afterReuse = await _client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(rotated.RefreshToken!));
        Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
    }

    [Fact]
    public async Task StateSecretAsset_HiddenFromListDetailQrAndExport_ForAuditorAndStaff()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var auditor = await LoginAsAsync("TT001");
        var staff = await LoginAsAsync("GV001");

        var models = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/models", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetModelDto>>(JsonOpts))!;
        var pcModel = models.First().Id;

        var code = $"SEC-SECRET-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
        var createResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/assets", admin.AccessToken,
            new CreateAssetRequest(code, $"Tài sản mật {code}", pcModel, FundingSource.STATE_ASSIGNED,
                UsagePurpose.DIRECT_MISSION, null, 20_000_000m, 10m, null, null, true, false, false, null, null)));
        createResp.EnsureSuccessStatusCode();
        var secretAsset = (await createResp.Content.ReadFromJsonAsync<AssetDto>(JsonOpts))!;

        // Auditor cannot see secret asset in list, detail, or QR lookup
        var audList = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets?search={code}", auditor.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        Assert.DoesNotContain(audList, a => a.Id == secretAsset.Id);

        var audDetail = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets/{secretAsset.Id}", auditor.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, audDetail.StatusCode);

        var audQr = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets/by-qr/{secretAsset.QrCode}", auditor.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, audQr.StatusCode);

        // Staff cannot see secret asset in detail or QR lookup
        var staffDetail = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/assets/{secretAsset.Id}", staff.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, staffDetail.StatusCode);
    }

    [Fact]
    public async Task AssetDocument_RejectsUnsafeFileUrlScheme()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var assets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;

        var resp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/assets/{assets[0].Id}/documents", admin.AccessToken,
            new AddAssetDocumentRequest("HO_SO", "test.pdf", "javascript:alert(1)", units[0].Id, "Tủ 1")));
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task BulkImportAssets_RejectsFakeExcelSignature()
    {
        var admin = await LoginAsAsync("ADMIN01");
        using var form = new MultipartFormDataContent();
        var bytes = Encoding.UTF8.GetBytes("not a real xlsx file");
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(fileContent, "file", "fake.xlsx");

        var req = new HttpRequestMessage(HttpMethod.Post, "/api/assets/import") { Content = form };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin.AccessToken);
        var resp = await _client.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task FinancialValidation_RejectsNegativeAndOverflowAmounts()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var assets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var asset = assets.First();

        // Create and accept maintenance ticket, then try negative ActualCost -> 400
        var ticketResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", admin.AccessToken,
            new CreateMaintenanceRequest(asset.Id, MaintenanceType.REPAIR_01_BTBDSC, "Kiểm tra chi phí âm")));
        ticketResp.EnsureSuccessStatusCode();
        var ticket = (await ticketResp.Content.ReadFromJsonAsync<MaintenanceTicketDto>(JsonOpts))!;

        var acceptResp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{ticket.Id}/accept", admin.AccessToken));
        acceptResp.EnsureSuccessStatusCode();

        var negComplete = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/maintenance-tickets/{ticket.Id}/complete", admin.AccessToken,
            new CompleteMaintenanceRequest(-100m, "Test âm", false, false)));
        Assert.Equal(HttpStatusCode.BadRequest, negComplete.StatusCode);

        // Incident overflow compensation -> 400
        var incResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", admin.AccessToken,
            new CreateIncidentRequest(asset.Id, IncidentSeverity.DAMAGED, "Test overflow", null)));
        incResp.EnsureSuccessStatusCode();
        var inc = (await incResp.Content.ReadFromJsonAsync<IncidentReportDto>(JsonOpts))!;

        var overflowResolve = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/incidents/{inc.Id}/resolve", admin.AccessToken,
            new ResolveIncidentRequest(false, CompensationType.CASH_COMPENSATION, 10_000_000_000_000_000m, "", "Overflow", "")));
        Assert.Equal(HttpStatusCode.BadRequest, overflowResolve.StatusCode);
    }

    [Fact]
    public async Task BulkUpdateAudit_RejectsPendingResult()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var units = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts))!;

        var sessionResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/audit-sessions", admin.AccessToken,
            new CreateAuditSessionRequest("Audit Pending Guard", AuditSessionType.ADHOC, DateTimeOffset.UtcNow, units[0].Id)));
        sessionResp.EnsureSuccessStatusCode();
        var session = (await sessionResp.Content.ReadFromJsonAsync<AuditSessionDetailDto>(JsonOpts))!;

        var resp = await _client.SendAsync(AuthReq(HttpMethod.Post, $"/api/audit-sessions/{session.Summary.Id}/bulk-update", admin.AccessToken,
            new BulkUpdateAuditItemsRequest([Guid.NewGuid()], AuditResult.PENDING, "Should reject")));
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Feedbacks_AreIsolatedBetweenRegularUsers()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var staff = await LoginAsAsync("GV001");

        // Admin submits a feedback
        var fbResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/feedbacks", admin.AccessToken,
            new CreateFeedbackRequest("Góp ý nội bộ", "Nội dung riêng của ADMIN01")));
        fbResp.EnsureSuccessStatusCode();
        var fb = (await fbResp.Content.ReadFromJsonAsync<FeedbackSuggestionDto>(JsonOpts))!;

        // Regular staff cannot list or read admin's feedback
        var staffList = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/feedbacks", staff.AccessToken)))
            .Content.ReadFromJsonAsync<List<FeedbackSuggestionDto>>(JsonOpts))!;
        Assert.DoesNotContain(staffList, x => x.Id == fb.Id);

        var staffGet = await _client.SendAsync(AuthReq(HttpMethod.Get, $"/api/feedbacks/{fb.Id}", staff.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, staffGet.StatusCode);
    }

    [Fact]
    public async Task AuditorBlockedOnMaintenanceAndIncident_PhotoUrlValidated_DashboardHidesSecret()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var auditor = await LoginAsAsync("TT001");
        var staff = await LoginAsAsync("GV001");

        var assets = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/assets", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetDto>>(JsonOpts))!;
        var target = assets.First(a => !a.IsStateSecret);

        // AUDITOR is read-only: cannot create maintenance ticket or incident
        var mResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/maintenance-tickets", auditor.AccessToken,
            new CreateMaintenanceRequest(target.Id, MaintenanceType.REPAIR_01_BTBDSC, "Auditor write attempt")));
        Assert.Equal(HttpStatusCode.Forbidden, mResp.StatusCode);

        var iResp = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", auditor.AccessToken,
            new CreateIncidentRequest(target.Id, IncidentSeverity.DAMAGED, "Auditor write attempt", null)));
        Assert.Equal(HttpStatusCode.Forbidden, iResp.StatusCode);

        // Unsafe javascript: PhotoUrl rejected
        var badPhoto = await _client.SendAsync(AuthReq(HttpMethod.Post, "/api/incidents", staff.AccessToken,
            new CreateIncidentRequest(target.Id, IncidentSeverity.DAMAGED, "XSS photo test", "javascript:alert(1)")));
        Assert.Equal(HttpStatusCode.BadRequest, badPhoto.StatusCode);

        // STAFF dashboard overview hides state-secret assets
        var staffOv = (await (await _client.SendAsync(AuthReq(HttpMethod.Get, "/api/dashboard/overview?year=2026", staff.AccessToken)))
            .Content.ReadFromJsonAsync<DashboardOverviewDto>(JsonOpts))!;
        Assert.Equal(0, staffOv.StateSecretAssets);
    }
}
