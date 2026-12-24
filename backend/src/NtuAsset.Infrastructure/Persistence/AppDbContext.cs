using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Entities;

namespace NtuAsset.Infrastructure.Persistence;

internal sealed class UtcDateTimeOffsetConverter()
    : ValueConverter<DateTimeOffset, DateTimeOffset>(
        v => v.ToUniversalTime(),
        v => v.ToUniversalTime());

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<OrganizationUnit> OrganizationUnitsSet => Set<OrganizationUnit>();
    public DbSet<Location> LocationsSet => Set<Location>();
    public DbSet<User> UsersSet => Set<User>();
    public DbSet<UserRole> UserRolesSet => Set<UserRole>();
    public DbSet<RefreshToken> RefreshTokensSet => Set<RefreshToken>();
    public DbSet<ApproverDelegation> ApproverDelegationsSet => Set<ApproverDelegation>();
    public DbSet<AuditLog> AuditLogsSet => Set<AuditLog>();
    public DbSet<Notification> NotificationsSet => Set<Notification>();
    public DbSet<SystemSetting> SystemSettingsSet => Set<SystemSetting>();

    // Phase 3 DbSets
    public DbSet<AssetCategory> AssetCategoriesSet => Set<AssetCategory>();
    public DbSet<QuotaStandard> QuotaStandardsSet => Set<QuotaStandard>();
    public DbSet<AssetModel> AssetModelsSet => Set<AssetModel>();
    public DbSet<Asset> AssetsSet => Set<Asset>();
    public DbSet<AssetDocument> AssetDocumentsSet => Set<AssetDocument>();
    public DbSet<AssetRevaluation> AssetRevaluationsSet => Set<AssetRevaluation>();
    public DbSet<ProcurementPlan> ProcurementPlansSet => Set<ProcurementPlan>();
    public DbSet<TransferRequest> TransferRequestsSet => Set<TransferRequest>();
    public DbSet<TransferMinuteItem> TransferMinuteItemsSet => Set<TransferMinuteItem>();
    public DbSet<DisposalRequest> DisposalRequestsSet => Set<DisposalRequest>();
    public DbSet<ConsumableBatch> ConsumableBatchesSet => Set<ConsumableBatch>();
    public DbSet<ConsumableTransaction> ConsumableTransactionsSet => Set<ConsumableTransaction>();
    public DbSet<SoftwareLicense> SoftwareLicensesSet => Set<SoftwareLicense>();
    public DbSet<LicenseAssignment> LicenseAssignmentsSet => Set<LicenseAssignment>();

    // Phase 4 DbSets
    public DbSet<MaintenanceTicket> MaintenanceTicketsSet => Set<MaintenanceTicket>();
    public DbSet<IncidentReport> IncidentReportsSet => Set<IncidentReport>();
    public DbSet<AuditSession> AuditSessionsSet => Set<AuditSession>();
    public DbSet<AuditItem> AuditItemsSet => Set<AuditItem>();
    public DbSet<AssetUsageLog> AssetUsageLogsSet => Set<AssetUsageLog>();
    public DbSet<GatePassLog> GatePassLogsSet => Set<GatePassLog>();
    public DbSet<ExploitationContract> ExploitationContractsSet => Set<ExploitationContract>();
    public DbSet<RegulationDocument> RegulationDocumentsSet => Set<RegulationDocument>();
    public DbSet<FeedbackSuggestion> FeedbackSuggestionsSet => Set<FeedbackSuggestion>();

    public IQueryable<OrganizationUnit> OrganizationUnits => OrganizationUnitsSet;
    public IQueryable<Location> Locations => LocationsSet;
    public IQueryable<User> Users => UsersSet;
    public IQueryable<UserRole> UserRoles => UserRolesSet;
    public IQueryable<RefreshToken> RefreshTokens => RefreshTokensSet;
    public IQueryable<ApproverDelegation> ApproverDelegations => ApproverDelegationsSet;
    public IQueryable<AuditLog> AuditLogs => AuditLogsSet;
    public IQueryable<Notification> Notifications => NotificationsSet;
    public IQueryable<SystemSetting> SystemSettings => SystemSettingsSet;

    public IQueryable<AssetCategory> AssetCategories => AssetCategoriesSet;
    public IQueryable<QuotaStandard> QuotaStandards => QuotaStandardsSet;
    public IQueryable<AssetModel> AssetModels => AssetModelsSet;
    public IQueryable<Asset> Assets => AssetsSet;
    public IQueryable<AssetDocument> AssetDocuments => AssetDocumentsSet;
    public IQueryable<AssetRevaluation> AssetRevaluations => AssetRevaluationsSet;
    public IQueryable<ProcurementPlan> ProcurementPlans => ProcurementPlansSet;
    public IQueryable<TransferRequest> TransferRequests => TransferRequestsSet;
    public IQueryable<TransferMinuteItem> TransferMinuteItems => TransferMinuteItemsSet;
    public IQueryable<DisposalRequest> DisposalRequests => DisposalRequestsSet;
    public IQueryable<ConsumableBatch> ConsumableBatches => ConsumableBatchesSet;
    public IQueryable<ConsumableTransaction> ConsumableTransactions => ConsumableTransactionsSet;
    public IQueryable<SoftwareLicense> SoftwareLicenses => SoftwareLicensesSet;
    public IQueryable<LicenseAssignment> LicenseAssignments => LicenseAssignmentsSet;

    public IQueryable<MaintenanceTicket> MaintenanceTickets => MaintenanceTicketsSet;
    public IQueryable<IncidentReport> IncidentReports => IncidentReportsSet;
    public IQueryable<AuditSession> AuditSessions => AuditSessionsSet;
    public IQueryable<AuditItem> AuditItems => AuditItemsSet;
    public IQueryable<AssetUsageLog> AssetUsageLogs => AssetUsageLogsSet;
    public IQueryable<GatePassLog> GatePassLogs => GatePassLogsSet;
    public IQueryable<ExploitationContract> ExploitationContracts => ExploitationContractsSet;
    public IQueryable<RegulationDocument> RegulationDocuments => RegulationDocumentsSet;
    public IQueryable<FeedbackSuggestion> FeedbackSuggestions => FeedbackSuggestionsSet;

    void IAppDbContext.Add<T>(T entity) => base.Add(entity);
    void IAppDbContext.AddRange<T>(IEnumerable<T> entities) => base.AddRange(entities);
    void IAppDbContext.Remove<T>(T entity) => base.Remove(entity);
    void IAppDbContext.RemoveRange<T>(IEnumerable<T> entities) => base.RemoveRange(entities);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default)
    {
        if (!Database.IsRelational())
        {
            await action(ct);
            return;
        }

        await using var tx = await Database.BeginTransactionAsync(ct);
        try
        {
            await action(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            try { await tx.RollbackAsync(ct); } catch { /* transaction may already be disposed by provider */ }
            throw;
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.Properties<DateTimeOffset>()
            .HaveConversion<UtcDateTimeOffsetConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        var isPostgres = Database.IsNpgsql();

        void ConfigureJsonDoc<TEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<JsonDocument> prop)
            where TEntity : class
        {
            if (isPostgres) prop.HasColumnType("jsonb");
            else prop.HasConversion(v => v.RootElement.GetRawText(), v => JsonDocument.Parse(v, default));
        }

        void ConfigureNullableJsonDoc<TEntity>(Microsoft.EntityFrameworkCore.Metadata.Builders.PropertyBuilder<JsonDocument?> prop)
            where TEntity : class
        {
            if (isPostgres) prop.HasColumnType("jsonb");
            else prop.HasConversion(
                v => v == null ? null : v.RootElement.GetRawText(),
                v => v == null ? null : JsonDocument.Parse(v, default));
        }

        // === Phase 2 Entities ===
        modelBuilder.Entity<OrganizationUnit>(e =>
        {
            e.ToTable("organization_units");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.Property(x => x.Level).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasOne(x => x.ParentUnit).WithMany(x => x.ChildUnits).HasForeignKey(x => x.ParentUnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Location>(e =>
        {
            e.ToTable("locations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.Property(x => x.LocationType).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => x.CustodianUserId);
            e.HasOne(x => x.Unit).WithMany(x => x.Locations).HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ParentLocation).WithMany(x => x.ChildLocations).HasForeignKey(x => x.ParentLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CustodianUser).WithMany().HasForeignKey(x => x.CustodianUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<User>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.Id);
            e.Property(x => x.EmployeeCode).HasMaxLength(50).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            e.HasIndex(x => x.EmployeeCode).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.HasOne(x => x.Unit).WithMany(x => x.Users).HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserRole>(e =>
        {
            e.ToTable("user_roles");
            e.HasKey(x => x.Id);
            e.Property(x => x.RoleCode).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.HasIndex(x => new { x.UserId, x.RoleCode });
            e.HasOne(x => x.User).WithMany(x => x.UserRoles).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_tokens");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(256).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User).WithMany(x => x.RefreshTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApproverDelegation>(e =>
        {
            e.ToTable("approver_delegations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Scope).HasMaxLength(50).IsRequired();
            e.Property(x => x.DecisionRefNo).HasMaxLength(100);
            e.HasOne(x => x.Delegator).WithMany().HasForeignKey(x => x.DelegatorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Delegate).WithMany().HasForeignKey(x => x.DelegateId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.EntityName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.Property(x => x.DocumentRefNo).HasMaxLength(100);
            ConfigureNullableJsonDoc<AuditLog>(e.Property(x => x.BeforeJson));
            ConfigureNullableJsonDoc<AuditLog>(e.Property(x => x.AfterJson));
            if (isPostgres) e.HasIndex(x => x.AfterJson).HasMethod("gin");
            e.HasIndex(x => new { x.EntityName, x.EntityId, x.OccurredAt });
            e.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.ToTable("notifications");
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(255).IsRequired();
            e.Property(x => x.Category).HasMaxLength(50).IsRequired();
            e.HasOne(x => x.RecipientUser).WithMany().HasForeignKey(x => x.RecipientUserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SystemSetting>(e =>
        {
            e.ToTable("system_settings");
            e.HasKey(x => x.Id);
            e.Property(x => x.Key).HasMaxLength(100).IsRequired();
            e.Property(x => x.GroupName).HasMaxLength(60).IsRequired();
            ConfigureJsonDoc<SystemSetting>(e.Property(x => x.ValueJson));
            e.HasIndex(x => x.Key).IsUnique();
        });

        // === Phase 3 Entities ===
        modelBuilder.Entity<AssetCategory>(e =>
        {
            e.ToTable("asset_categories");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.AssetClass).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.DefaultDepreciationRate).HasPrecision(5, 2);
            ConfigureJsonDoc<AssetCategory>(e.Property(x => x.SpecSchemaJson));
            e.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<QuotaStandard>(e =>
        {
            e.ToTable("quota_standards");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.Property(x => x.QuotaCategory).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.ApprovalStatus).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.MaxUnitPrice).HasPrecision(18, 2);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasOne(x => x.AssetCategory).WithMany(c => c.QuotaStandards).HasForeignKey(x => x.AssetCategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AssetModel>(e =>
        {
            e.ToTable("asset_models");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.Property(x => x.Manufacturer).HasMaxLength(150).IsRequired();
            ConfigureJsonDoc<AssetModel>(e.Property(x => x.DefaultSpecsJson));
            e.HasIndex(x => x.Code).IsUnique();
            e.HasOne(x => x.Category).WithMany(c => c.Models).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Asset>(e =>
        {
            e.ToTable("assets");
            e.HasKey(x => x.Id);
            e.Property(x => x.AssetCode).HasMaxLength(60).IsRequired();
            e.Property(x => x.BatchCode).HasMaxLength(60);
            e.Property(x => x.ReceiptVoucherNo).HasMaxLength(60);
            e.Property(x => x.QrCode).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.BatchCode);
            e.HasIndex(x => x.PurchaseYear);
            e.HasIndex(x => x.ReceiptVoucherNo);
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.Property(x => x.AssetClass).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.FundingSource).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.UsagePurpose).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.OriginalCost).HasPrecision(18, 2);
            e.Property(x => x.DepreciationRate).HasPrecision(5, 2);
            e.Property(x => x.AccumulatedDepreciation).HasPrecision(18, 2);
            e.Property(x => x.RemainingValue).HasPrecision(18, 2);
            e.Property(x => x.InsurancePolicyNo).HasMaxLength(100);
            ConfigureJsonDoc<Asset>(e.Property(x => x.CustomSpecsJson));

            e.HasIndex(x => x.AssetCode).IsUnique();
            e.HasIndex(x => x.QrCode).IsUnique();
            e.HasIndex(x => new { x.ManagingUnitId, x.Status });
            e.HasIndex(x => x.OperatorUserId);
            if (isPostgres)
            {
                e.HasIndex(x => x.CustomSpecsJson).HasMethod("gin");
                e.HasIndex(x => new { x.IsStateSecret, x.Status }).HasFilter("\"IsStateSecret\" = false");
            }

            e.HasOne(x => x.Model).WithMany(m => m.Assets).HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ManagingUnit).WithMany().HasForeignKey(x => x.ManagingUnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.HomeLocation).WithMany().HasForeignKey(x => x.HomeLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CurrentLocation).WithMany().HasForeignKey(x => x.CurrentLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedUser).WithMany().HasForeignKey(x => x.AssignedUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.OperatorUser).WithMany().HasForeignKey(x => x.OperatorUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.QuotaStandard).WithMany().HasForeignKey(x => x.QuotaStandardId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.ReplacesAsset).WithMany().HasForeignKey(x => x.ReplacesAssetId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AssetDocument>(e =>
        {
            e.ToTable("asset_documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.DocType).HasMaxLength(50).IsRequired();
            e.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            e.Property(x => x.FileUrl).HasMaxLength(500).IsRequired();
            e.Property(x => x.ArchiveLocationNote).HasMaxLength(255);
            e.HasOne(x => x.Asset).WithMany(a => a.Documents).HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PhysicalArchiveUnit).WithMany().HasForeignKey(x => x.PhysicalArchiveUnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.UploadedBy).WithMany().HasForeignKey(x => x.UploadedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AssetRevaluation>(e =>
        {
            e.ToTable("asset_revaluations");
            e.HasKey(x => x.Id);
            e.Property(x => x.Reason).HasConversion<string>().HasMaxLength(50).IsRequired();
            e.Property(x => x.OldOriginalCost).HasPrecision(18, 2);
            e.Property(x => x.NewOriginalCost).HasPrecision(18, 2);
            e.Property(x => x.DecisionNo).HasMaxLength(100).IsRequired();
            e.HasOne(x => x.Asset).WithMany(a => a.Revaluations).HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ApprovedBy).WithMany().HasForeignKey(x => x.ApprovedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProcurementPlan>(e =>
        {
            e.ToTable("procurement_plans");
            e.HasKey(x => x.Id);
            e.Property(x => x.PlanCode).HasMaxLength(60).IsRequired();
            e.Property(x => x.Title).HasMaxLength(255).IsRequired();
            e.Property(x => x.BudgetSource).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.TotalEstimatedCost).HasPrecision(18, 2);
            ConfigureJsonDoc<ProcurementPlan>(e.Property(x => x.LineItemsJson));
            e.HasIndex(x => x.PlanCode).IsUnique();
            e.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TransferRequest>(e =>
        {
            e.ToTable("transfer_requests", t => t.HasCheckConstraint("CK_transfer_payment_zero", "\"PaymentAmount\" = 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestNo).HasMaxLength(60).IsRequired();
            e.Property(x => x.Scope).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.PaymentAmount).HasPrecision(18, 2);
            e.Property(x => x.SignedMinuteFileName).HasMaxLength(255);
            e.Property(x => x.SignedMinuteFilePath).HasMaxLength(500);
            e.HasIndex(x => x.RequestNo).IsUnique();
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.FromUnit).WithMany().HasForeignKey(x => x.FromUnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToUnit).WithMany().HasForeignKey(x => x.ToUnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.FromLocation).WithMany().HasForeignKey(x => x.FromLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToLocation).WithMany().HasForeignKey(x => x.ToLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TransferMinuteItem>(e =>
        {
            e.ToTable("transfer_minute_items");
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.TransferRequestId, x.AssetId }).IsUnique();
            e.HasOne(x => x.TransferRequest).WithMany(t => t.Items).HasForeignKey(x => x.TransferRequestId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.FromLocation).WithMany().HasForeignKey(x => x.FromLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToLocation).WithMany().HasForeignKey(x => x.ToLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ToAssignedUser).WithMany().HasForeignKey(x => x.ToAssignedUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DisposalRequest>(e =>
        {
            e.ToTable("disposal_requests");
            e.HasKey(x => x.Id);
            e.Property(x => x.RequestNo).HasMaxLength(60).IsRequired();
            e.Property(x => x.Method).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.DestroyTechnique).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.ProceedsAmount).HasPrecision(18, 2);
            e.Property(x => x.ExpenseAmount).HasPrecision(18, 2);
            e.Property(x => x.NetSupplementAmount).HasPrecision(18, 2);
            e.Property(x => x.DecisionRefNo).HasMaxLength(100);
            e.HasIndex(x => x.RequestNo).IsUnique();
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ConsumableBatch>(e =>
        {
            e.ToTable("consumable_batches", t => t.HasCheckConstraint("CK_consumable_qty_nonnegative", "\"QuantityOnHand\" >= 0"));
            e.HasKey(x => x.Id);
            e.Property(x => x.BatchCode).HasMaxLength(60).IsRequired();
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.Property(x => x.MeasureUnit).HasMaxLength(40).IsRequired();
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.HasIndex(x => x.BatchCode).IsUnique();
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ConsumableTransaction>(e =>
        {
            e.ToTable("consumable_transactions");
            e.HasKey(x => x.Id);
            e.Property(x => x.TxType).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.HasOne(x => x.Batch).WithMany(b => b.Transactions).HasForeignKey(x => x.BatchId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SoftwareLicense>(e =>
        {
            e.ToTable("software_licenses");
            e.HasKey(x => x.Id);
            e.Property(x => x.Code).HasMaxLength(60).IsRequired();
            e.Property(x => x.Name).HasMaxLength(255).IsRequired();
            e.Property(x => x.Vendor).HasMaxLength(150).IsRequired();
            e.Property(x => x.LicenseKeyMasked).HasMaxLength(150);
            e.Property(x => x.OriginalCost).HasPrecision(18, 2);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasOne(x => x.ManagingUnit).WithMany().HasForeignKey(x => x.ManagingUnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LicenseAssignment>(e =>
        {
            e.ToTable("license_assignments");
            e.HasKey(x => x.Id);
            e.HasOne(x => x.License).WithMany(l => l.Assignments).HasForeignKey(x => x.LicenseId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        // === Phase 4 Entities ===
        modelBuilder.Entity<MaintenanceTicket>(e =>
        {
            e.ToTable("maintenance_tickets");
            e.HasKey(x => x.Id);
            e.Property(x => x.FormCode).HasMaxLength(60).IsRequired();
            e.Property(x => x.MaintenanceType).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.ActualCost).HasPrecision(18, 2);
            e.Property(x => x.TechnicianReportNote).HasMaxLength(2000);
            e.HasIndex(x => x.FormCode).IsUnique();
            e.HasIndex(x => x.AssignedTechnicianId);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ReportedBy).WithMany().HasForeignKey(x => x.ReportedById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedTechnician).WithMany().HasForeignKey(x => x.AssignedTechnicianId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<IncidentReport>(e =>
        {
            e.ToTable("incident_reports");
            e.HasKey(x => x.Id);
            e.Property(x => x.ReportNo).HasMaxLength(60).IsRequired();
            e.Property(x => x.Severity).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.CompensationType).HasConversion<string>().HasMaxLength(40);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.CompensationAmount).HasPrecision(18, 2);
            e.HasIndex(x => x.ReportNo).IsUnique();
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditSession>(e =>
        {
            e.ToTable("audit_sessions");
            e.HasKey(x => x.Id);
            e.Property(x => x.SessionCode).HasMaxLength(60).IsRequired();
            e.Property(x => x.Title).HasMaxLength(255).IsRequired();
            e.Property(x => x.SessionType).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.SessionCode).IsUnique();
            e.HasOne(x => x.ScopeUnit).WithMany().HasForeignKey(x => x.ScopeUnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditItem>(e =>
        {
            e.ToTable("audit_items");
            e.HasKey(x => x.Id);
            e.Property(x => x.Result).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.AdjustmentStatus).HasConversion<string>().HasMaxLength(30).IsRequired();
            if (isPostgres)
                e.HasIndex(x => new { x.SessionId, x.AssetId }).IsUnique().HasFilter("\"AssetId\" IS NOT NULL");
            e.HasOne(x => x.Session).WithMany(s => s.Items).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ExpectedLocation).WithMany().HasForeignKey(x => x.ExpectedLocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ActualLocation).WithMany().HasForeignKey(x => x.ActualLocationId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AssetUsageLog>(e =>
        {
            e.ToTable("asset_usage_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.HoursUsed).HasPrecision(10, 2);
            e.HasIndex(x => new { x.AssetId, x.UsageDate });
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.LoggedBy).WithMany().HasForeignKey(x => x.LoggedById).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GatePassLog>(e =>
        {
            e.ToTable("gate_pass_logs");
            e.HasKey(x => x.Id);
            e.Property(x => x.Purpose).HasMaxLength(255).IsRequired();
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.CarrierUser).WithMany().HasForeignKey(x => x.CarrierUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SecurityUser).WithMany().HasForeignKey(x => x.SecurityUserId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExploitationContract>(e =>
        {
            e.ToTable("exploitation_contracts");
            e.HasKey(x => x.Id);
            e.Property(x => x.ProposalNo).HasMaxLength(60).IsRequired();
            e.Property(x => x.ContractNo).HasMaxLength(60).IsRequired();
            e.Property(x => x.PartnerName).HasMaxLength(255).IsRequired();
            e.Property(x => x.LeaseMethod).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(40).IsRequired();
            e.Property(x => x.ContractValue).HasPrecision(18, 2);
            e.Property(x => x.LesseeAddedInvestmentValue).HasPrecision(18, 2);
            e.Property(x => x.CostDepreciation).HasPrecision(18, 2);
            e.Property(x => x.CostValuationAuction).HasPrecision(18, 2);
            e.Property(x => x.CostManagement).HasPrecision(18, 2);
            e.Property(x => x.CostOther).HasPrecision(18, 2);
            e.HasIndex(x => x.ContractNo).IsUnique();
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RegulationDocument>(e =>
        {
            e.ToTable("regulation_documents");
            e.HasKey(x => x.Id);
            e.Property(x => x.DocNumber).HasMaxLength(80).IsRequired();
            e.Property(x => x.Title).HasMaxLength(300).IsRequired();
            e.Property(x => x.Category).HasMaxLength(50).IsRequired();
            e.HasIndex(x => x.DocNumber).IsUnique();
        });

        modelBuilder.Entity<FeedbackSuggestion>(e =>
        {
            e.ToTable("feedback_suggestions");
            e.HasKey(x => x.Id);
            e.Property(x => x.Subject).HasMaxLength(255).IsRequired();
            e.Property(x => x.Status).HasMaxLength(30).IsRequired();
            e.HasOne(x => x.SubmittedBy).WithMany().HasForeignKey(x => x.SubmittedById).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
