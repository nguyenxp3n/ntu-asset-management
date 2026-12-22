using NtuAsset.Domain.Entities;

namespace NtuAsset.Application.Interfaces;

public interface IAppDbContext
{
    IQueryable<OrganizationUnit> OrganizationUnits { get; }
    IQueryable<Location> Locations { get; }
    IQueryable<User> Users { get; }
    IQueryable<UserRole> UserRoles { get; }
    IQueryable<RefreshToken> RefreshTokens { get; }
    IQueryable<ApproverDelegation> ApproverDelegations { get; }
    IQueryable<AuditLog> AuditLogs { get; }
    IQueryable<Notification> Notifications { get; }
    IQueryable<SystemSetting> SystemSettings { get; }

    // Phase 3: Asset Core, Lifecycle & Inventory
    IQueryable<AssetCategory> AssetCategories { get; }
    IQueryable<QuotaStandard> QuotaStandards { get; }
    IQueryable<AssetModel> AssetModels { get; }
    IQueryable<Asset> Assets { get; }
    IQueryable<AssetDocument> AssetDocuments { get; }
    IQueryable<AssetRevaluation> AssetRevaluations { get; }
    IQueryable<ProcurementPlan> ProcurementPlans { get; }
    IQueryable<TransferRequest> TransferRequests { get; }
    IQueryable<TransferMinuteItem> TransferMinuteItems { get; }
    IQueryable<DisposalRequest> DisposalRequests { get; }
    IQueryable<ConsumableBatch> ConsumableBatches { get; }
    IQueryable<ConsumableTransaction> ConsumableTransactions { get; }
    IQueryable<SoftwareLicense> SoftwareLicenses { get; }
    IQueryable<LicenseAssignment> LicenseAssignments { get; }

    // Phase 4: Operations, QR Audit, Exploitation & Public Disclosure
    IQueryable<MaintenanceTicket> MaintenanceTickets { get; }
    IQueryable<IncidentReport> IncidentReports { get; }
    IQueryable<AuditSession> AuditSessions { get; }
    IQueryable<AuditItem> AuditItems { get; }
    IQueryable<AssetUsageLog> AssetUsageLogs { get; }
    IQueryable<GatePassLog> GatePassLogs { get; }
    IQueryable<ExploitationContract> ExploitationContracts { get; }
    IQueryable<RegulationDocument> RegulationDocuments { get; }
    IQueryable<FeedbackSuggestion> FeedbackSuggestions { get; }

    void Add<T>(T entity) where T : class;
    void AddRange<T>(IEnumerable<T> entities) where T : class;
    void Remove<T>(T entity) where T : class;
    void RemoveRange<T>(IEnumerable<T> entities) where T : class;

    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken ct = default);
}
