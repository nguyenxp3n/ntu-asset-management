using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using NtuAsset.Api.Middleware;
using NtuAsset.Api.Security;
using NtuAsset.Application.Interfaces;
using NtuAsset.Application.Services;
using NtuAsset.Domain.Enums;
using NtuAsset.Infrastructure.Excel;
using NtuAsset.Infrastructure.Exports;
using NtuAsset.Infrastructure.Persistence;
using NtuAsset.Infrastructure.Security;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Configuration
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwtOptions.SecretKey) || Encoding.UTF8.GetByteCount(jwtOptions.SecretKey) < 32)
{
    throw new InvalidOperationException("Jwt:SecretKey is required and must be at least 32 bytes (256 bits). Set Jwt__SecretKey environment variable.");
}
if (!builder.Environment.IsDevelopment() && jwtOptions.SecretKey.Contains("CHANGE_IN_PROD", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("Placeholder Jwt:SecretKey is not allowed outside Development.");
}

// Database (PostgreSQL via Npgsql)
var connStr = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connStr))
{
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is required. Set ConnectionStrings__DefaultConnection environment variable.");
}
builder.Services.AddDbContext<AppDbContext>(opt => opt.UseNpgsql(connStr));

builder.Services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

// Infrastructure & Application Services
builder.Services.AddScoped<IPasswordHasherService, PasswordHasherService>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IExcelUserImportService, ExcelUserImportService>();
builder.Services.AddScoped<IExcelAssetImportService, ExcelAssetImportService>();
builder.Services.AddScoped<IExportDocumentService, ExportDocumentService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<AdminUserService>();
builder.Services.AddScoped<DelegationService>();
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<AssetCatalogService>();
builder.Services.AddScoped<AssetLifecycleService>();
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<OperationsService>();
builder.Services.AddScoped<PublicDisclosureService>();
builder.Services.AddScoped<DashboardService>();

// Authentication & Live DB-Backed RBAC (BR-16, BR-17)
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidAudience = jwtOptions.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey)),
            ClockSkew = TimeSpan.FromSeconds(10)
        };
    });

builder.Services.AddScoped<IAuthorizationHandler, ActiveRoleAuthorizationHandler>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(PolicyNames.ActiveUser, p => p.AddRequirements(new ActiveRoleRequirement()))
    .AddPolicy(PolicyNames.AdminOnly, p => p.AddRequirements(new ActiveRoleRequirement(SystemRole.INFRA_IT_ADMIN)))
    .AddPolicy(PolicyNames.AdminOrRector, p => p.AddRequirements(new ActiveRoleRequirement(SystemRole.INFRA_IT_ADMIN, SystemRole.RECTOR)))
    .AddPolicy(PolicyNames.FinanceOrAdmin, p => p.AddRequirements(new ActiveRoleRequirement(SystemRole.INFRA_IT_ADMIN, SystemRole.FINANCE_STAFF, SystemRole.RECTOR)))
    .AddPolicy(PolicyNames.UnitManagerOrAdmin, p => p.AddRequirements(new ActiveRoleRequirement(SystemRole.INFRA_IT_ADMIN, SystemRole.UNIT_MANAGER, SystemRole.FINANCE_STAFF, SystemRole.RECTOR)))
    .AddPolicy(PolicyNames.UnitAssetOperator, p => p.AddRequirements(new ActiveRoleRequirement(
        SystemRole.INFRA_IT_ADMIN, SystemRole.UNIT_MANAGER, SystemRole.FINANCE_STAFF, SystemRole.RECTOR, SystemRole.ASSET_TECHNICIAN)))
    .AddPolicy(PolicyNames.AuditOperator, p => p.AddRequirements(new ActiveRoleRequirement(
        SystemRole.INFRA_IT_ADMIN, SystemRole.FINANCE_STAFF, SystemRole.UNIT_MANAGER, SystemRole.ASSET_TECHNICIAN, SystemRole.LAB_COORD)))
    .AddPolicy(PolicyNames.MaintenanceExecutor, p => p.AddRequirements(new ActiveRoleRequirement(
        SystemRole.INFRA_IT_ADMIN, SystemRole.ASSET_TECHNICIAN)))
    .AddPolicy(PolicyNames.AuditViewer, p => p.AddRequirements(new ActiveRoleRequirement(
        SystemRole.INFRA_IT_ADMIN, SystemRole.RECTOR, SystemRole.FINANCE_STAFF, SystemRole.AUDITOR)))
    .AddPolicy(PolicyNames.GateSecurityOrAdmin, p => p.AddRequirements(new ActiveRoleRequirement(
        SystemRole.GATE_SECURITY, SystemRole.INFRA_IT_ADMIN)))
    .AddPolicy(PolicyNames.OperationalStaff, p => p.AddRequirements(new ActiveRoleRequirement(
        SystemRole.INFRA_IT_ADMIN, SystemRole.RECTOR, SystemRole.FINANCE_STAFF, SystemRole.LAB_COORD,
        SystemRole.UNIT_MANAGER, SystemRole.ASSET_TECHNICIAN, SystemRole.STAFF, SystemRole.GATE_SECURITY)));

// Controllers & OpenAPI (.NET 10 + Scalar UI)
builder.Services.AddControllers()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddOpenApi();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddRateLimiter(opt =>
{
    opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    var authPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:AuthPermitPerMinute")
        ?? (builder.Environment.IsDevelopment() ? 120 : 20);
    var publicExportPermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:PublicExportPermitPerMinute")
        ?? (builder.Environment.IsDevelopment() ? 120 : 30);

    opt.AddPolicy("AuthStrict", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    opt.AddPolicy("PublicExport", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = publicExportPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

builder.Services.AddCors(opt =>
{
    opt.AddPolicy("NtuFrontend", p => p
        .WithOrigins("http://localhost:5173", "http://localhost:3000", "http://127.0.0.1:5173")
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

var app = builder.Build();

// Auto-migrate & Seed Data on startup
if (!app.Configuration.GetValue<bool>("SkipAutoMigration"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();
    if (db.Database.IsRelational())
        await db.Database.MigrateAsync();
    else
        await db.Database.EnsureCreatedAsync();

    var seedDemoData = app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("SeedDemoData");
    if (seedDemoData)
    {
        await NtuSeedData.SeedAsync(db, hasher);
        await NtuSeedAssetData.SeedAsync(db);
        await NtuSeedPhase4Data.SeedAsync(db);
    }
}

app.UseExceptionHandler();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    if (app.Configuration.GetValue("EnableHttpsRedirection", true))
    {
        app.UseHttpsRedirection();
    }
}

app.Use(async (context, next) =>
{
    context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
    context.Response.Headers.TryAdd("X-Frame-Options", "DENY");
    context.Response.Headers.TryAdd("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.TryAdd("Permissions-Policy", "camera=(self), microphone=(), geolocation=()");

    var path = context.Request.Path.Value ?? string.Empty;
    if (path.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith("/api/admin/users", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.Pragma = "no-cache";
    }

    await next();
});

app.UseCors("NtuFrontend");
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/api/health", () => Results.Ok(new { status = "healthy", system = "NTU Asset Management API (.NET 10 LTS)", regulation = "686/QD-DHNT" }));

app.Run();

public partial class Program;
