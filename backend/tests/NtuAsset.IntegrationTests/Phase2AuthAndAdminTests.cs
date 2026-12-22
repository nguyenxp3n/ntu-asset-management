using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Enums;
using NtuAsset.Infrastructure.Persistence;

namespace NtuAsset.IntegrationTests;

public class NtuTestFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"NtuPhase2Test_{Guid.NewGuid():N}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(opt => opt.UseInMemoryDatabase(_dbName));
        });
    }
}

public class Phase2AuthAndAdminTests : IClassFixture<NtuTestFactory>
{
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public Phase2AuthAndAdminTests(NtuTestFactory factory)
    {
        _client = factory.CreateClient();
    }

    private async Task<LoginResponse> LoginAsAsync(string identifier, string password = "Ntu@2026")
    {
        var resp = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest(identifier, password));
        resp.EnsureSuccessStatusCode();
        var data = await resp.Content.ReadFromJsonAsync<LoginResponse>(JsonOpts);
        Assert.NotNull(data);
        return data!;
    }

    private HttpRequestMessage AuthorizedRequest(HttpMethod method, string url, string token, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            req.Content = JsonContent.Create(body);
        return req;
    }

    [Fact]
    public async Task Login_WorksWithEmployeeCodeAndEmail_RejectsWrongPassword()
    {
        var byCode = await LoginAsAsync("ADMIN01");
        Assert.Equal("ADMIN01", byCode.User.EmployeeCode);
        Assert.Contains("INFRA_IT_ADMIN", byCode.User.ActiveRoles);
        Assert.False(byCode.RequirePasswordChange);

        var byEmail = await LoginAsAsync("an.nv@ntu.edu.vn");
        Assert.Equal("GV001", byEmail.User.EmployeeCode);
        Assert.Contains("STAFF", byEmail.User.ActiveRoles);

        var wrong = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("ADMIN01", "WrongPass123"));
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [Fact]
    public async Task Rbac_NonAdminCannotAccessAdminUsersEndpoint_Returns403()
    {
        var staffLogin = await LoginAsAsync("GV001");
        var resp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/admin/users", staffLogin.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);

        var unitMgrLogin = await LoginAsAsync("TDV_CNTT");
        var resp2 = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/admin/users", unitMgrLogin.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, resp2.StatusCode);
    }

    [Fact]
    public async Task AdminCreateUser_ForcesPasswordChangeOnFirstLogin_AndLockBlocksImmediately()
    {
        var admin = await LoginAsAsync("ADMIN01");

        // Get units
        var unitsResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/org-units", admin.AccessToken));
        var units = await unitsResp.Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var cnttUnit = units!.First(u => u.Code == "K_CNTT");

        // Create new user with MustChangePassword = true
        var createReq = new CreateUserRequest(
            "GV_NEW01",
            "TS. Lê Hoàng Nam",
            "nam.lh@ntu.edu.vn",
            cnttUnit.Id,
            "Init@2026",
            MustChangePassword: true,
            [new RoleAssignmentInput(SystemRole.STAFF)]);

        var createResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/admin/users", admin.AccessToken, createReq));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<CreateUserResult>(JsonOpts);
        Assert.Equal("GV_NEW01", created!.User.EmployeeCode);

        // First login requires password change
        var firstLogin = await LoginAsAsync("GV_NEW01", "Init@2026");
        Assert.True(firstLogin.RequirePasswordChange);
        Assert.Null(firstLogin.RefreshToken);

        // Temp token must be blocked from accessing org-units
        var blockedResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/org-units", firstLogin.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, blockedResp.StatusCode);

        // Change password succeeds and grants full access
        var changeResp = await _client.SendAsync(AuthorizedRequest(
            HttpMethod.Post, "/api/auth/change-password", firstLogin.AccessToken,
            new ChangePasswordRequest("Init@2026", "NewStrong@2026")));
        changeResp.EnsureSuccessStatusCode();
        var afterChange = await changeResp.Content.ReadFromJsonAsync<LoginResponse>(JsonOpts);
        Assert.False(afterChange!.RequirePasswordChange);
        Assert.NotNull(afterChange.RefreshToken);

        var okResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/org-units", afterChange.AccessToken));
        Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);

        // Admin locks user -> existing JWT immediately returns 403
        var lockResp = await _client.SendAsync(AuthorizedRequest(
            HttpMethod.Patch, $"/api/admin/users/{created.User.Id}/status", admin.AccessToken,
            new ToggleUserStatusRequest(false)));
        lockResp.EnsureSuccessStatusCode();

        var afterLockResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/org-units", afterChange.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, afterLockResp.StatusCode);
    }

    [Fact]
    public async Task BR17_ExpiredAuditorIsBlocked_ActiveAuditorCanReadAuditLogsOnly()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var unitsResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/org-units", admin.AccessToken));
        var units = await unitsResp.Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var bgh = units!.First(u => u.Code == "BGH");

        // Create expired auditor
        var expReq = new CreateUserRequest(
            "TT_EXP01", "Cán bộ kiểm tra hết hạn", "tt.exp@ntu.edu.vn", bgh.Id, "Ntu@2026", false,
            [new RoleAssignmentInput(SystemRole.AUDITOR, DateTimeOffset.UtcNow.AddDays(-30), DateTimeOffset.UtcNow.AddDays(-1))]);
        var expCreate = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/admin/users", admin.AccessToken, expReq));
        Assert.Equal(HttpStatusCode.Created, expCreate.StatusCode);

        var expLogin = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("TT_EXP01", "Ntu@2026"));
        Assert.Equal(HttpStatusCode.Forbidden, expLogin.StatusCode);

        // Active seeded auditor (TT001) can read audit logs, cannot manage users
        var activeAuditor = await LoginAsAsync("TT001");
        var logsResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/audit-logs", activeAuditor.AccessToken));
        Assert.Equal(HttpStatusCode.OK, logsResp.StatusCode);

        var adminResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/admin/users", activeAuditor.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, adminResp.StatusCode);
    }

    [Fact]
    public async Task BR16_DelegationFromRectorToViceRector_ReflectsInProfileAndRevokesCleanly()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var usersResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/admin/users", admin.AccessToken));
        var users = await usersResp.Content.ReadFromJsonAsync<List<AdminUserDto>>(JsonOpts);
        var rector = users!.First(u => u.EmployeeCode == "HT001");
        var viceRector = users!.First(u => u.EmployeeCode == "PHT001");

        var delReq = new CreateDelegationRequest(
            rector.Id, viceRector.Id, "TRANSFER", "123/UQ-ĐHNT",
            DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddDays(30));

        var createDel = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/admin/delegations", admin.AccessToken, delReq));
        Assert.Equal(HttpStatusCode.Created, createDel.StatusCode);
        var delegation = await createDel.Content.ReadFromJsonAsync<DelegationDto>(JsonOpts);
        Assert.True(delegation!.IsCurrentlyActive);

        // Vice Rector profile shows active delegation
        var phtLogin = await LoginAsAsync("PHT001");
        Assert.Contains(phtLogin.User.ActiveDelegations, d => d.Scope == "TRANSFER" && d.DecisionRefNo == "123/UQ-ĐHNT");

        // Revoke delegation
        var revokeResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Delete, $"/api/admin/delegations/{delegation.Id}", admin.AccessToken));
        Assert.Equal(HttpStatusCode.NoContent, revokeResp.StatusCode);

        var phtMeResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/auth/me", phtLogin.AccessToken));
        var phtProfile = await phtMeResp.Content.ReadFromJsonAsync<UserProfileDto>(JsonOpts);
        Assert.DoesNotContain(phtProfile!.ActiveDelegations, d => d.Id == delegation.Id);
    }

    [Fact]
    public async Task BulkImportUsersExcel_DownloadsTemplateAndImportsSuccessfully()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var tplResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/admin/users/import-template", admin.AccessToken));
        tplResp.EnsureSuccessStatusCode();
        var bytes = await tplResp.Content.ReadAsByteArrayAsync();
        Assert.True(bytes.Length > 1000);

        using var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(fileContent, "file", "Mau_Nhap_TaiKhoan_NTU.xlsx");

        var req = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users/import") { Content = form };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", admin.AccessToken);
        var importResp = await _client.SendAsync(req);
        importResp.EnsureSuccessStatusCode();

        var result = await importResp.Content.ReadFromJsonAsync<BulkImportUsersResult>(JsonOpts);
        Assert.Equal(2, result!.CreatedCount);
        Assert.Equal(0, result.FailedCount);
    }

    [Fact]
    public async Task F006_Logout_SucceedsWithEmptyBodyOrNullRefreshToken()
    {
        var staff = await LoginAsAsync("GV001");

        // Empty JSON object {}
        var resp1 = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/auth/logout", staff.AccessToken, new { }));
        Assert.Equal(HttpStatusCode.NoContent, resp1.StatusCode);

        // Explicit { refreshToken: null }
        var resp2 = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/auth/logout", staff.AccessToken, new RefreshTokenRequest(null)));
        Assert.Equal(HttpStatusCode.NoContent, resp2.StatusCode);

        // Completely empty HTTP body
        var resp3 = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/auth/logout", staff.AccessToken));
        Assert.Equal(HttpStatusCode.NoContent, resp3.StatusCode);
    }

    [Fact]
    public async Task F009_F013_UpdateUserValidatesRequiredFields_AndLiveRoleDowngradeBlocksImmediately()
    {
        var admin = await LoginAsAsync("ADMIN01");
        var units = await (await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/org-units", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<OrganizationUnitDto>>(JsonOpts);
        var cntt = units!.First(u => u.Code == "K_CNTT");
        var cats = await (await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/categories", admin.AccessToken)))
            .Content.ReadFromJsonAsync<List<AssetCategoryDto>>(JsonOpts);

        // Create UNIT_MANAGER user who can create procurement plans
        var createResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/admin/users", admin.AccessToken,
            new CreateUserRequest(
                "UM_DOWN_01",
                "Trưởng ĐV Test Hạ Quyền",
                "um.down01@ntu.edu.vn",
                cntt.Id,
                "Init@2026",
                MustChangePassword: false,
                [new RoleAssignmentInput(SystemRole.UNIT_MANAGER)])));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = (await createResp.Content.ReadFromJsonAsync<CreateUserResult>(JsonOpts))!;

        var umLogin = await LoginAsAsync("UM_DOWN_01", "Init@2026");

        // F-013: UpdateUser rejects empty FullName or Email (400)
        var emptyName = await _client.SendAsync(AuthorizedRequest(HttpMethod.Put, $"/api/admin/users/{created.User.Id}", admin.AccessToken,
            new UpdateUserRequest("   ", "um.down01@ntu.edu.vn", cntt.Id, [new RoleAssignmentInput(SystemRole.UNIT_MANAGER)])));
        Assert.Equal(HttpStatusCode.BadRequest, emptyName.StatusCode);

        var emptyEmail = await _client.SendAsync(AuthorizedRequest(HttpMethod.Put, $"/api/admin/users/{created.User.Id}", admin.AccessToken,
            new UpdateUserRequest("Trưởng ĐV Test", " ", cntt.Id, [new RoleAssignmentInput(SystemRole.UNIT_MANAGER)])));
        Assert.Equal(HttpStatusCode.BadRequest, emptyEmail.StatusCode);

        // Before downgrade: UNIT_MANAGER can create procurement plan for own unit
        var planReq = new CreateProcurementPlanRequest(2027, cntt.Id, BudgetSource.CAREER_DEV_FUND, "KH Trước Hạ Quyền", null,
            [new ProcurementLineItem(cats![0].Id, "Thiết bị test", 1, 5_000_000m)]);
        var beforeResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/procurement-plans", umLogin.AccessToken, planReq));
        Assert.Equal(HttpStatusCode.Created, beforeResp.StatusCode);

        // F-009: Admin downgrades user in DB from UNIT_MANAGER -> STAFF
        var downgradeResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Put, $"/api/admin/users/{created.User.Id}", admin.AccessToken,
            new UpdateUserRequest("Trưởng ĐV Test Hạ Quyền", "um.down01@ntu.edu.vn", cntt.Id, [new RoleAssignmentInput(SystemRole.STAFF)])));
        downgradeResp.EnsureSuccessStatusCode();

        // Previously issued JWT immediately gets 403 on UnitManagerOrAdmin endpoint without re-login
        var afterResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Post, "/api/procurement-plans", umLogin.AccessToken, planReq));
        Assert.Equal(HttpStatusCode.Forbidden, afterResp.StatusCode);

        // Still allowed on ActiveUser endpoint
        var orgResp = await _client.SendAsync(AuthorizedRequest(HttpMethod.Get, "/api/org-units", umLogin.AccessToken));
        Assert.Equal(HttpStatusCode.OK, orgResp.StatusCode);
    }
}
