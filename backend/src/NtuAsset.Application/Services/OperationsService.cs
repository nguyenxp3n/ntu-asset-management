using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.Services;

public class OperationsService(
    IAppDbContext db,
    IAuditLogService audit,
    AssetCatalogService catalog)
{
    private const decimal MaxMonetaryAmount = 10_000_000_000_000_000m;
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> AuditSessionLocks = new();
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> ContractLocks = new();
    // ===================== WF-03: BẢO TRÌ & SỬA CHỮA (01/BTBDSC) =====================
    public async Task<List<MaintenanceTicketDto>> ListMaintenanceAsync(
        Guid actorId, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var query = db.MaintenanceTickets
            .Include(t => t.Asset).ThenInclude(a => a.ManagingUnit)
            .Include(t => t.ReportedBy)
            .Include(t => t.AssignedTechnician)
            .AsQueryable();

        if (!canSeeStateSecret)
            query = query.Where(t => !t.Asset.IsStateSecret);

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(t =>
                subtree.Contains(t.Asset.ManagingUnitId) ||
                t.AssignedTechnicianId == actorId ||
                t.ReportedById == actorId);
        }

        var tickets = await query.OrderByDescending(t => t.CreatedAt).ToListAsync(ct);

        var costByAsset = tickets
            .GroupBy(t => t.AssetId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.ActualCost));

        return tickets.Select(t => MapTicket(t, costByAsset.GetValueOrDefault(t.AssetId))).ToList();
    }

    public async Task<List<AssignableUserDto>> ListMaintenanceTechniciansAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .Where(u => u.IsActive && u.UserRoles.Any(r =>
                (r.RoleCode == SystemRole.ASSET_TECHNICIAN || r.RoleCode == SystemRole.INFRA_IT_ADMIN) &&
                (!r.ValidFrom.HasValue || r.ValidFrom.Value <= now) &&
                (!r.ValidTo.HasValue || r.ValidTo.Value >= now)))
            .OrderBy(u => u.Unit.Name)
            .ThenBy(u => u.FullName)
            .Select(u => new AssignableUserDto(u.Id, u.EmployeeCode, u.FullName, u.UnitId, u.Unit.Name))
            .ToListAsync(ct);
    }

    public async Task<MaintenanceTicketDto> CreateMaintenanceAsync(
        Guid actorId, Guid? restrictUnitId, bool canSeeStateSecret, CreateMaintenanceRequest req, CancellationToken ct = default)
    {
        var asset = await db.Assets.Include(a => a.ManagingUnit).FirstOrDefaultAsync(a => a.Id == req.AssetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);
        if (asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(asset.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn chỉ được lập phiếu bảo trì cho tài sản thuộc phạm vi đơn vị mình.", 403);
        }
        if (asset.Status is AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF)
            throw new DomainException("ASSET_TERMINAL_STATUS",
                $"Tài sản đã ở trạng thái kết thúc vòng đời ({asset.Status}), không thể lập phiếu bảo trì/sửa chữa.", 422);

        var formCode = $"01/BTBDSC-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(100, 999)}";
        var ticket = new MaintenanceTicket
        {
            FormCode = formCode,
            AssetId = asset.Id,
            ReportedById = actorId,
            MaintenanceType = req.MaintenanceType,
            IssueDescription = req.IssueDescription.Trim(),
            Status = WorkflowStatus.PENDING_REVIEW
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(ticket);
            audit.StageLog("MaintenanceTicket", ticket.Id, "CREATE_MAINTENANCE_01_BTBDSC", actorId,
                after: new { ticket.FormCode, asset.AssetCode, ticket.MaintenanceType, ticket.IssueDescription },
                documentRefNo: ticket.FormCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTicketDtoAsync(ticket.Id, ct);
    }

    public async Task<MaintenanceTicketDto> AcceptMaintenanceAsync(
        Guid htAdminId, Guid ticketId, Guid? assignedTechnicianId = null, CancellationToken ct = default)
    {
        var ticket = await db.MaintenanceTickets.Include(t => t.Asset).FirstOrDefaultAsync(t => t.Id == ticketId, ct)
            ?? throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (ticket.Status != WorkflowStatus.PENDING_REVIEW)
            throw new DomainException("INVALID_WORKFLOW_STATE", "Chỉ được tiếp nhận phiếu sửa chữa đang ở trạng thái Chờ thẩm định.", 422);

        User? technician = null;
        if (assignedTechnicianId.HasValue)
            technician = await ValidateMaintenanceTechnicianAsync(assignedTechnicianId.Value, ticket.Asset.IsStateSecret, ct);

        await db.ExecuteInTransactionAsync(async token =>
        {
            ticket.Status = WorkflowStatus.APPROVED;
            ticket.HandledByHtId = htAdminId;
            ticket.AssignedTechnicianId = technician?.Id;
            ticket.Asset.Status = AssetStatus.UNDER_MAINTENANCE;
            ticket.UpdatedAt = DateTimeOffset.UtcNow;

            if (technician is not null)
            {
                db.Add(new Notification
                {
                    RecipientUserId = technician.Id,
                    Category = "MAINTENANCE_ASSIGNED",
                    Title = $"Phân công bảo trì / sửa chữa ({ticket.FormCode})",
                    Message = $"Bạn được Phòng HT&CNTT phân công xử lý phiếu {ticket.FormCode} cho thiết bị {ticket.Asset.AssetCode} ({ticket.Asset.Name})."
                });
            }

            audit.StageLog("MaintenanceTicket", ticket.Id, "ACCEPT_MAINTENANCE", htAdminId,
                after: new { ticket.FormCode, AssetStatus = "UNDER_MAINTENANCE", AssignedTechnicianId = technician?.Id },
                documentRefNo: ticket.FormCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTicketDtoAsync(ticket.Id, ct);
    }

    public async Task<MaintenanceTicketDto> AssignMaintenanceTechnicianAsync(
        Guid htAdminId, Guid ticketId, Guid assignedTechnicianId, CancellationToken ct = default)
    {
        var ticket = await db.MaintenanceTickets.Include(t => t.Asset).FirstOrDefaultAsync(t => t.Id == ticketId, ct)
            ?? throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (ticket.Status != WorkflowStatus.APPROVED)
            throw new DomainException("INVALID_WORKFLOW_STATE", "Chỉ được phân công kỹ thuật viên cho phiếu đang ở trạng thái Đã tiếp nhận (APPROVED).", 422);

        var technician = await ValidateMaintenanceTechnicianAsync(assignedTechnicianId, ticket.Asset.IsStateSecret, ct);
        var beforeTechId = ticket.AssignedTechnicianId;

        await db.ExecuteInTransactionAsync(async token =>
        {
            ticket.AssignedTechnicianId = technician.Id;
            ticket.UpdatedAt = DateTimeOffset.UtcNow;

            db.Add(new Notification
            {
                RecipientUserId = technician.Id,
                Category = "MAINTENANCE_ASSIGNED",
                Title = $"Phân công bảo trì / sửa chữa ({ticket.FormCode})",
                Message = $"Bạn được Phòng HT&CNTT phân công xử lý phiếu {ticket.FormCode} cho thiết bị {ticket.Asset.AssetCode} ({ticket.Asset.Name})."
            });

            audit.StageLog("MaintenanceTicket", ticket.Id, "ASSIGN_MAINTENANCE_TECHNICIAN", htAdminId,
                before: new { AssignedTechnicianId = beforeTechId },
                after: new { AssignedTechnicianId = technician.Id, technician.EmployeeCode },
                documentRefNo: ticket.FormCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTicketDtoAsync(ticket.Id, ct);
    }

    public async Task<MaintenanceTicketDto> SubmitTechnicianReportAsync(
        Guid actorId, bool isAdmin, bool canSeeStateSecret, Guid ticketId, SubmitTechnicianMaintenanceRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.TechnicianReportNote))
            throw new DomainException("TECH_REPORT_REQUIRED", "Vui lòng nhập nội dung báo cáo kết quả kiểm tra/sửa chữa kỹ thuật.", 400);

        var trimmedNote = req.TechnicianReportNote.Trim();
        if (trimmedNote.Length > 2000)
            throw new DomainException("NOTE_TOO_LONG", "Nội dung báo cáo kết quả kiểm tra/sửa chữa tối đa 2000 ký tự.", 400);

        var ticket = await db.MaintenanceTickets.Include(t => t.Asset).FirstOrDefaultAsync(t => t.Id == ticketId, ct)
            ?? throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (ticket.Asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (!isAdmin && ticket.AssignedTechnicianId != actorId)
            throw new DomainException("MAINTENANCE_TECHNICIAN_FORBIDDEN",
                "Chỉ kỹ thuật viên được phân công xử lý phiếu này mới được gửi báo cáo kỹ thuật.", 403);
        if (ticket.Status != WorkflowStatus.APPROVED)
            throw new DomainException("INVALID_WORKFLOW_STATE",
                "Chỉ được gửi báo cáo kỹ thuật khi phiếu đang ở trạng thái Đã tiếp nhận (APPROVED).", 422);

        var now = DateTimeOffset.UtcNow;
        await db.ExecuteInTransactionAsync(async token =>
        {
            ticket.TechnicianReportNote = trimmedNote;
            ticket.IsRecoveryInitiative = req.IsRecoveryInitiative;
            ticket.TechnicianSuggestsUnrepairable = req.SuggestsUnrepairable;
            ticket.TechnicianSubmittedAt = now;
            ticket.UpdatedAt = now;

            var admins = await db.Users
                .Where(u => u.IsActive && u.UserRoles.Any(r => r.RoleCode == SystemRole.INFRA_IT_ADMIN))
                .Select(u => u.Id).Distinct().ToListAsync(token);

            foreach (var adminId in admins)
            {
                db.Add(new Notification
                {
                    RecipientUserId = adminId,
                    Category = "MAINTENANCE_TECH_SUBMITTED",
                    Title = $"KTV đã báo cáo kết quả sửa chữa ({ticket.FormCode})",
                    Message = $"Phiếu {ticket.FormCode} ({ticket.Asset.AssetCode}) đã có báo cáo kỹ thuật, chờ Phòng HT&CNTT nghiệm thu và chốt chi phí."
                });
            }

            audit.StageLog("MaintenanceTicket", ticket.Id, "TECHNICIAN_SUBMIT_MAINTENANCE", actorId,
                after: new
                {
                    ticket.FormCode,
                    ticket.TechnicianReportNote,
                    ticket.IsRecoveryInitiative,
                    ticket.TechnicianSuggestsUnrepairable
                },
                documentRefNo: ticket.FormCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTicketDtoAsync(ticket.Id, ct);
    }

    private async Task<User> ValidateMaintenanceTechnicianAsync(Guid userId, bool requiresStateSecretClearance, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var user = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new DomainException("TECHNICIAN_NOT_FOUND", "Không tìm thấy kỹ thuật viên được phân công.", 404);
        if (!user.IsActive)
            throw new DomainException("TECHNICIAN_INACTIVE", "Kỹ thuật viên được phân công đang bị khóa tài khoản.", 422);
        if (requiresStateSecretClearance)
        {
            var hasSecretClearance = user.UserRoles.Any(r =>
                r.RoleCode == SystemRole.INFRA_IT_ADMIN && r.IsCurrentlyValid(now));
            if (!hasSecretClearance)
                throw new DomainException("TECHNICIAN_SECRET_CLEARANCE_REQUIRED",
                    "Thiết bị thuộc danh mục bí mật nhà nước chỉ được phân công cho cán bộ Phòng HT&CNTT (INFRA_IT_ADMIN).", 422);
            return user;
        }
        var hasValidRole = user.UserRoles.Any(r =>
            (r.RoleCode == SystemRole.ASSET_TECHNICIAN || r.RoleCode == SystemRole.INFRA_IT_ADMIN) &&
            r.IsCurrentlyValid(now));
        if (!hasValidRole)
            throw new DomainException("TECHNICIAN_INVALID_ROLE", "Nhân sự được phân công phải có vai trò Kỹ thuật viên (ASSET_TECHNICIAN) hoặc Phòng HT&CNTT.", 422);
        return user;
    }

    public async Task<MaintenanceTicketDto> CompleteMaintenanceAsync(
        Guid htAdminId, Guid ticketId, CompleteMaintenanceRequest req, CancellationToken ct = default)
    {
        var ticket = await db.MaintenanceTickets
            .Include(t => t.Asset).ThenInclude(a => a.Model)
            .FirstOrDefaultAsync(t => t.Id == ticketId, ct)
            ?? throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (ticket.Status != WorkflowStatus.APPROVED)
            throw new DomainException("INVALID_WORKFLOW_STATE", "Chỉ được hoàn tất phiếu sửa chữa đã được tiếp nhận (APPROVED).", 422);

        if (req.ActualCost < 0 || req.ActualCost >= MaxMonetaryAmount)
            throw new DomainException("INVALID_MAINTENANCE_COST", "Chi phí sửa chữa thực tế phải từ 0 đến dưới 10^16.", 400);

        await db.ExecuteInTransactionAsync(async token =>
        {
            ticket.ActualCost = req.ActualCost;
            ticket.ResolutionNote = req.ResolutionNote.Trim();
            ticket.IsRecoveryInitiative = req.IsRecoveryInitiative;
            ticket.IsUnrepairable = req.IsUnrepairable;
            ticket.Status = WorkflowStatus.COMPLETED;
            ticket.CompletedAt = DateTimeOffset.UtcNow;
            ticket.UpdatedAt = DateTimeOffset.UtcNow;

            ticket.Asset.Status = req.IsUnrepairable
                ? AssetStatus.PENDING_DISPOSAL
                : (ticket.Asset.IsUnderLeaseOrJv ? AssetStatus.LEASED_OR_JV : AssetStatus.IN_USE);
            if (!req.IsUnrepairable && ticket.Asset.Model.MaintenanceIntervalDays.HasValue)
                ticket.Asset.NextMaintenanceDueDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(ticket.Asset.Model.MaintenanceIntervalDays.Value);
            ticket.Asset.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("MaintenanceTicket", ticket.Id, "COMPLETE_MAINTENANCE", htAdminId,
                after: new { ticket.FormCode, ticket.ActualCost, ticket.IsRecoveryInitiative, ticket.IsUnrepairable, NewAssetStatus = ticket.Asset.Status.ToString() },
                documentRefNo: ticket.FormCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTicketDtoAsync(ticket.Id, ct);
    }

    public async Task<MaintenanceTicketDto> GetMaintenanceDetailAsync(
        Guid id, Guid actorId, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var ticket = await db.MaintenanceTickets
            .Include(t => t.Asset)
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (ticket.Asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(ticket.Asset.ManagingUnitId) &&
                ticket.AssignedTechnicianId != actorId &&
                ticket.ReportedById != actorId)
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem phiếu bảo trì của đơn vị khác.", 403);
        }
        return await GetTicketDtoAsync(id, ct);
    }

    public async Task<MaintenanceTicketDto> UpdateMaintenanceAsync(Guid actorId, bool isAdmin, Guid id, UpdateMaintenanceRequest req, CancellationToken ct = default)
    {
        var ticket = await db.MaintenanceTickets.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (!isAdmin && ticket.ReportedById != actorId)
            throw new DomainException("MAINTENANCE_FORBIDDEN", "Bạn chỉ được chỉnh sửa phiếu bảo trì do chính mình tạo.", 403);
        if (ticket.Status != WorkflowStatus.PENDING_REVIEW)
            throw new DomainException("TICKET_LOCKED", "Chỉ được sửa phiếu bảo trì khi còn ở trạng thái Chờ thẩm định/tiếp nhận.", 422);

        var before = new { ticket.MaintenanceType, ticket.IssueDescription };
        await db.ExecuteInTransactionAsync(async token =>
        {
            ticket.MaintenanceType = req.MaintenanceType;
            ticket.IssueDescription = req.IssueDescription.Trim();
            ticket.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("MaintenanceTicket", ticket.Id, "UPDATE_MAINTENANCE", actorId,
                before: before, after: new { ticket.MaintenanceType, ticket.IssueDescription }, documentRefNo: ticket.FormCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTicketDtoAsync(ticket.Id, ct);
    }

    public async Task DeleteMaintenanceAsync(Guid actorId, bool isAdmin, Guid id, CancellationToken ct = default)
    {
        var ticket = await db.MaintenanceTickets.FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new DomainException("TICKET_NOT_FOUND", "Không tìm thấy phiếu sửa chữa.", 404);
        if (!isAdmin && ticket.ReportedById != actorId)
            throw new DomainException("MAINTENANCE_FORBIDDEN", "Bạn chỉ được xóa phiếu bảo trì do chính mình tạo.", 403);
        if (ticket.Status != WorkflowStatus.PENDING_REVIEW)
            throw new DomainException("TICKET_DELETE_FORBIDDEN", "Không thể xóa phiếu bảo trì đã tiếp nhận hoặc đã hoàn tất.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("MaintenanceTicket", ticket.Id, "DELETE_MAINTENANCE", actorId,
                before: new { ticket.FormCode, ticket.AssetId, ticket.IssueDescription }, documentRefNo: ticket.FormCode);
            db.Remove(ticket);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    // ===================== WF-07: BÁO SỰ CỐ QR XUYÊN ĐƠN VỊ (BR-19, BR-20) =====================
    public async Task<List<IncidentReportDto>> ListIncidentsAsync(
        Guid actorId, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var query = db.IncidentReports
            .Include(i => i.Asset).ThenInclude(a => a.ManagingUnit)
            .Include(i => i.Reporter)
            .AsQueryable();

        if (!canSeeStateSecret)
            query = query.Where(i => !i.Asset.IsStateSecret);

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(i => subtree.Contains(i.Asset.ManagingUnitId) || i.ReporterId == actorId);
        }

        var list = await query.OrderByDescending(i => i.CreatedAt).ToListAsync(ct);
        return list.Select(MapIncident).ToList();
    }

    /// <summary>
    /// BR-19 (Điều 30.3): Cho phép BẤT KỲ VC, NLĐ nào quét QR báo sự cố kể cả với tài sản không thuộc đơn vị mình.
    /// </summary>
    public async Task<IncidentReportDto> ReportIncidentAsync(
        Guid reporterId, Guid reporterUnitId, CreateIncidentRequest req, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var asset = await db.Assets
            .Include(a => a.ManagingUnit)
            .Include(a => a.CurrentLocation)
            .FirstOrDefaultAsync(a => a.Id == req.AssetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);
        if (asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);
        if (asset.Status is AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF)
            throw new DomainException("ASSET_TERMINAL_STATUS",
                $"Tài sản đã ở trạng thái kết thúc vòng đời ({asset.Status}), không thể báo sự cố.", 422);

        var isCrossUnit = reporterUnitId != asset.ManagingUnitId;
        var reportNo = $"SC-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        var incident = new IncidentReport
        {
            ReportNo = reportNo,
            AssetId = asset.Id,
            ReporterId = reporterId,
            IsCrossUnitReport = isCrossUnit,
            Severity = req.Severity,
            Description = req.Description.Trim(),
            PhotoUrl = ValidateSafePhotoUrl(req.PhotoUrl),
            Status = WorkflowStatus.PENDING_REVIEW
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            if (req.Severity is IncidentSeverity.LOST or IncidentSeverity.DESTROYED_DISASTER)
                asset.Status = AssetStatus.LOST_OR_DAMAGED;

            db.Add(incident);

            // Gửi thông báo đến Phòng HT&CNTT, và (nếu không phải tài sản mật BR-11) đến Trưởng đơn vị chủ quản + KTV/Custodian trực tiếp phụ trách
            var notifyUsers = asset.IsStateSecret
                ? await db.Users
                    .Where(u => u.IsActive && u.UserRoles.Any(r => r.RoleCode == SystemRole.INFRA_IT_ADMIN))
                    .Select(u => u.Id).Distinct().ToListAsync(token)
                : await db.Users
                    .Where(u => u.IsActive && (
                        u.UserRoles.Any(r => r.RoleCode == SystemRole.INFRA_IT_ADMIN)
                        || (u.UnitId == asset.ManagingUnitId && u.UserRoles.Any(r => r.RoleCode == SystemRole.UNIT_MANAGER))
                        || (asset.OperatorUserId.HasValue && u.Id == asset.OperatorUserId.Value)
                        || (asset.CurrentLocation != null && asset.CurrentLocation.CustodianUserId.HasValue && u.Id == asset.CurrentLocation.CustodianUserId.Value)))
                    .Select(u => u.Id).Distinct().ToListAsync(token);

            foreach (var uid in notifyUsers)
            {
                db.Add(new Notification
                {
                    RecipientUserId = uid,
                    Category = isCrossUnit ? "CROSS_UNIT_INCIDENT" : "INCIDENT",
                    Title = isCrossUnit ? $"Báo sự cố QR xuyên đơn vị ({reportNo})" : $"Báo sự cố tài sản ({reportNo})",
                    Message = $"Tài sản {asset.AssetCode} ({asset.Name}): {incident.Description}"
                });
            }

            audit.StageLog("IncidentReport", incident.Id, "REPORT_INCIDENT_QR", reporterId,
                after: new { incident.ReportNo, asset.AssetCode, incident.IsCrossUnitReport, incident.Severity },
                documentRefNo: incident.ReportNo);
            await db.SaveChangesAsync(token);
        }, ct);

        var saved = await db.IncidentReports.Include(i => i.Asset).ThenInclude(a => a.ManagingUnit).Include(i => i.Reporter)
            .FirstAsync(i => i.Id == incident.Id, ct);
        return MapIncident(saved);
    }

    /// <summary>
    /// BR-20 (Điều 30.2): Xử lý mất/hủy hoại: bất khả kháng -> ghi giảm WRITTEN_OFF; bồi thường hiện vật -> tạo tài sản thay thế gắn ReplacesAssetId.
    /// </summary>
    public async Task<IncidentReportDto> ResolveIncidentAsync(Guid actorId, Guid incidentId, ResolveIncidentRequest req, CancellationToken ct = default)
    {
        if (req.CompensationAmount.HasValue && (req.CompensationAmount.Value < 0 || req.CompensationAmount.Value >= MaxMonetaryAmount))
            throw new DomainException("INVALID_COMPENSATION_AMOUNT", "Số tiền bồi thường phải từ 0 đến dưới 10^16.", 400);

        var inc = await db.IncidentReports
            .Include(i => i.Asset).ThenInclude(a => a.Model)
            .Include(i => i.Asset).ThenInclude(a => a.ManagingUnit)
            .Include(i => i.Reporter)
            .FirstOrDefaultAsync(i => i.Id == incidentId, ct)
            ?? throw new DomainException("INCIDENT_NOT_FOUND", "Không tìm thấy báo cáo sự cố.", 404);
        if (inc.Status is WorkflowStatus.COMPLETED or WorkflowStatus.CANCELLED)
            throw new DomainException("INVALID_WORKFLOW_STATE", "Báo cáo sự cố này đã được xử lý trước đó.", 422);

        string? repCode = null;
        if (!req.IsForceMajeure && req.CompensationType == CompensationType.IN_KIND_REPLACEMENT)
        {
            repCode = string.IsNullOrWhiteSpace(req.ReplacementAssetCode)
                ? $"BT-{inc.Asset.AssetCode}"
                : req.ReplacementAssetCode.Trim().ToUpperInvariant();
            var repCandidates = await db.Assets
                .Where(a => a.AssetCode.Length == repCode.Length)
                .Select(a => a.AssetCode)
                .ToListAsync(ct);
            if (repCandidates.Any(c => string.Equals(c, repCode, StringComparison.OrdinalIgnoreCase)))
                throw new DomainException("DUPLICATE_ASSET_CODE", $"Mã tài sản thay thế '{repCode}' đã tồn tại trên hệ thống.", 409);
        }

        await db.ExecuteInTransactionAsync(async token =>
        {
            inc.IsForceMajeure = req.IsForceMajeure;
            inc.CompensationType = req.IsForceMajeure ? CompensationType.NONE_FORCE_MAJEURE : req.CompensationType;
            inc.CompensationAmount = req.CompensationAmount;
            inc.ResolutionNote = req.ResolutionNote.Trim();
            inc.Status = WorkflowStatus.COMPLETED;
            inc.ResolvedAt = DateTimeOffset.UtcNow;

            if (inc.Severity is IncidentSeverity.LOST or IncidentSeverity.DESTROYED_DISASTER)
            {
                inc.Asset.Status = AssetStatus.WRITTEN_OFF;
                inc.Asset.RemainingValue = 0;
            }

            if (repCode is not null)
            {
                var repAsset = new Asset
                {
                    AssetCode = repCode,
                    QrCode = $"NTU-QR-{repCode}",
                    Name = string.IsNullOrWhiteSpace(req.ReplacementAssetName) ? $"Tài sản bồi thường thay {inc.Asset.Name}" : req.ReplacementAssetName.Trim(),
                    ModelId = inc.Asset.ModelId,
                    AssetClass = inc.Asset.AssetClass,
                    Status = AssetStatus.IN_STOCK,
                    FundingSource = FundingSource.SPONSORSHIP_DONATION_JV,
                    UsagePurpose = inc.Asset.UsagePurpose,
                    ManagingUnitId = inc.Asset.ManagingUnitId,
                    OriginalCost = req.CompensationAmount ?? inc.Asset.OriginalCost,
                    RemainingValue = req.CompensationAmount ?? inc.Asset.OriginalCost,
                    ReplacesAssetId = inc.AssetId // BR-20
                };
                db.Add(repAsset);
                inc.ReplacementAssetId = repAsset.Id;
            }

            audit.StageLog("IncidentReport", inc.Id, "RESOLVE_INCIDENT", actorId,
                after: new { inc.ReportNo, inc.IsForceMajeure, inc.CompensationType, inc.ReplacementAssetId },
                documentRefNo: inc.ReportNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return MapIncident(inc);
    }

    public async Task<IncidentReportDto> GetIncidentDetailAsync(
        Guid id, Guid actorId, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var inc = await db.IncidentReports
            .Include(i => i.Asset).ThenInclude(a => a.ManagingUnit)
            .Include(i => i.Reporter)
            .FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new DomainException("INCIDENT_NOT_FOUND", "Không tìm thấy báo cáo sự cố.", 404);
        if (inc.Asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("INCIDENT_NOT_FOUND", "Không tìm thấy báo cáo sự cố.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(inc.Asset.ManagingUnitId) && inc.ReporterId != actorId)
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem báo cáo sự cố của đơn vị khác.", 403);
        }
        return MapIncident(inc);
    }

    public async Task<IncidentReportDto> UpdateIncidentAsync(Guid actorId, bool isAdmin, Guid id, UpdateIncidentRequest req, CancellationToken ct = default)
    {
        var inc = await db.IncidentReports
            .Include(i => i.Asset).ThenInclude(a => a.ManagingUnit)
            .Include(i => i.Reporter)
            .FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new DomainException("INCIDENT_NOT_FOUND", "Không tìm thấy báo cáo sự cố.", 404);
        if (!isAdmin && inc.ReporterId != actorId)
            throw new DomainException("INCIDENT_FORBIDDEN", "Bạn chỉ được chỉnh sửa báo cáo sự cố do chính mình gửi.", 403);
        if (inc.Status != WorkflowStatus.PENDING_REVIEW)
            throw new DomainException("INCIDENT_LOCKED", "Chỉ được sửa báo cáo sự cố khi chưa xử lý.", 422);

        var before = new { inc.Severity, inc.Description, inc.PhotoUrl };
        await db.ExecuteInTransactionAsync(async token =>
        {
            inc.Severity = req.Severity;
            inc.Description = req.Description.Trim();
            inc.PhotoUrl = ValidateSafePhotoUrl(req.PhotoUrl);
            inc.UpdatedAt = DateTimeOffset.UtcNow;

            if (req.Severity is IncidentSeverity.LOST or IncidentSeverity.DESTROYED_DISASTER)
            {
                if (inc.Asset.Status is not (AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF))
                {
                    inc.Asset.Status = AssetStatus.LOST_OR_DAMAGED;
                    inc.Asset.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }
            else if (inc.Asset.Status == AssetStatus.LOST_OR_DAMAGED)
            {
                var hasOtherSevereOpen = await db.IncidentReports.AnyAsync(
                    x => x.AssetId == inc.AssetId
                         && x.Id != inc.Id
                         && x.Status != WorkflowStatus.COMPLETED
                         && x.Status != WorkflowStatus.CANCELLED
                         && (x.Severity == IncidentSeverity.LOST || x.Severity == IncidentSeverity.DESTROYED_DISASTER), token);
                if (!hasOtherSevereOpen)
                {
                    inc.Asset.Status = inc.Asset.AssignedUserId.HasValue || inc.Asset.PutInUseDate.HasValue
                        ? AssetStatus.IN_USE
                        : AssetStatus.IN_STOCK;
                    inc.Asset.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }

            audit.StageLog("IncidentReport", inc.Id, "UPDATE_INCIDENT", actorId,
                before: before, after: new { inc.Severity, inc.Description }, documentRefNo: inc.ReportNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return MapIncident(inc);
    }

    public async Task DeleteIncidentAsync(Guid actorId, bool isAdmin, Guid id, CancellationToken ct = default)
    {
        var inc = await db.IncidentReports.Include(i => i.Asset).FirstOrDefaultAsync(i => i.Id == id, ct)
            ?? throw new DomainException("INCIDENT_NOT_FOUND", "Không tìm thấy báo cáo sự cố.", 404);
        if (!isAdmin && inc.ReporterId != actorId)
            throw new DomainException("INCIDENT_FORBIDDEN", "Bạn chỉ được xóa báo cáo sự cố do chính mình gửi.", 403);
        if (inc.Status != WorkflowStatus.PENDING_REVIEW)
            throw new DomainException("INCIDENT_DELETE_FORBIDDEN", "Không thể xóa báo cáo sự cố đã xử lý hoàn tất.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            if (inc.Asset.Status == AssetStatus.LOST_OR_DAMAGED)
            {
                var hasOtherSevereOpen = await db.IncidentReports.AnyAsync(
                    x => x.AssetId == inc.AssetId
                         && x.Id != inc.Id
                         && x.Status != WorkflowStatus.COMPLETED
                         && x.Status != WorkflowStatus.CANCELLED
                         && (x.Severity == IncidentSeverity.LOST || x.Severity == IncidentSeverity.DESTROYED_DISASTER), token);
                if (!hasOtherSevereOpen)
                {
                    inc.Asset.Status = inc.Asset.AssignedUserId.HasValue || inc.Asset.PutInUseDate.HasValue
                        ? AssetStatus.IN_USE
                        : AssetStatus.IN_STOCK;
                    inc.Asset.UpdatedAt = DateTimeOffset.UtcNow;
                }
            }
            audit.StageLog("IncidentReport", inc.Id, "DELETE_INCIDENT", actorId,
                before: new { inc.ReportNo, inc.AssetId, inc.Severity }, documentRefNo: inc.ReportNo);
            db.Remove(inc);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    // ===================== WF-08: KIỂM KÊ QR MỐC 0H00 NGÀY 01/01 (BR-13) =====================
    public async Task<List<AuditSessionSummaryDto>> ListAuditSessionsAsync(
        Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var sessions = await db.AuditSessions
            .Include(s => s.ScopeUnit)
            .Include(s => s.Items).ThenInclude(i => i.Asset)
            .Include(s => s.Items).ThenInclude(i => i.ActualLocation)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync(ct);

        HashSet<Guid>? actorSubtree = restrictUnitId.HasValue
            ? await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct)
            : null;
        var scannerUnits = actorSubtree is null
            ? null
            : await GetScannerUnitsAsync(sessions.SelectMany(s => s.Items), ct);

        var result = new List<AuditSessionSummaryDto>();
        foreach (var s in sessions)
        {
            if (restrictUnitId.HasValue && s.ScopeUnitId.HasValue)
            {
                var scopeSubtree = await catalog.GetUnitSubtreeIdsAsync(s.ScopeUnitId.Value, ct);
                if (!actorSubtree!.Contains(s.ScopeUnitId.Value) && !scopeSubtree.Contains(restrictUnitId.Value))
                    continue;
            }

            var visibleItems = FilterAuditItemsForScope(s.Items, actorSubtree, canSeeStateSecret, scannerUnits);
            result.Add(MapSessionSummary(s, visibleItems));
        }

        return result;
    }

    public async Task<AuditSessionDetailDto> GetAuditSessionDetailAsync(
        Guid sessionId, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var session = await db.AuditSessions
            .Include(s => s.ScopeUnit)
            .Include(s => s.Items).ThenInclude(i => i.Asset)
            .Include(s => s.Items).ThenInclude(i => i.ExpectedLocation)
            .Include(s => s.Items).ThenInclude(i => i.ActualLocation)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new DomainException("AUDIT_SESSION_NOT_FOUND", "Không tìm thấy đợt kiểm kê.", 404);

        HashSet<Guid>? actorSubtree = null;
        if (restrictUnitId.HasValue)
        {
            actorSubtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (session.ScopeUnitId.HasValue)
            {
                var scopeSubtree = await catalog.GetUnitSubtreeIdsAsync(session.ScopeUnitId.Value, ct);
                if (!actorSubtree.Contains(session.ScopeUnitId.Value) && !scopeSubtree.Contains(restrictUnitId.Value))
                    throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền truy cập đợt kiểm kê của đơn vị khác.", 403);
            }
        }

        var scannerUnits = actorSubtree is null ? null : await GetScannerUnitsAsync(session.Items, ct);
        var visibleItems = FilterAuditItemsForScope(session.Items, actorSubtree, canSeeStateSecret, scannerUnits);
        var items = visibleItems
            .OrderBy(i => i.Result)
            .Select(MapAuditItem)
            .ToList();

        return new AuditSessionDetailDto(MapSessionSummary(session, visibleItems), items);
    }

    private async Task<Dictionary<Guid, Guid>> GetScannerUnitsAsync(IEnumerable<AuditItem> items, CancellationToken ct)
    {
        var scannerIds = items
            .Where(i => i.Asset == null && i.ActualLocation == null && i.ScannedById.HasValue)
            .Select(i => i.ScannedById!.Value)
            .Distinct()
            .ToList();
        if (scannerIds.Count == 0) return [];
        return await db.Users
            .Where(u => scannerIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.UnitId, ct);
    }

    private static bool IsAuditItemInUnitSubtree(
        AuditItem item, HashSet<Guid> actorSubtree, IReadOnlyDictionary<Guid, Guid>? scannerUnits)
    {
        if (item.Asset is not null)
            return actorSubtree.Contains(item.Asset.ManagingUnitId);

        Guid? surplusUnitId = item.ActualLocation?.UnitId
            ?? (item.ScannedById.HasValue && scannerUnits is not null && scannerUnits.TryGetValue(item.ScannedById.Value, out var u) ? u : null);
        return surplusUnitId.HasValue && actorSubtree.Contains(surplusUnitId.Value);
    }

    private static List<AuditItem> FilterAuditItemsForScope(
        IEnumerable<AuditItem> items, HashSet<Guid>? actorSubtree, bool canSeeStateSecret,
        IReadOnlyDictionary<Guid, Guid>? scannerUnits = null)
    {
        return items.Where(i =>
            (canSeeStateSecret || i.Asset == null || !i.Asset.IsStateSecret) &&
            (actorSubtree == null || IsAuditItemInUnitSubtree(i, actorSubtree, scannerUnits)))
            .ToList();
    }

    public async Task<AuditSessionDetailDto> CreateAuditSessionAsync(Guid actorId, CreateAuditSessionRequest req, CancellationToken ct = default)
    {
        if (req.ScopeUnitId.HasValue && !await db.OrganizationUnits.AnyAsync(u => u.Id == req.ScopeUnitId.Value, ct))
            throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị phạm vi kiểm kê.", 404);

        var code = $"KK-{req.CutoffTimestamp:yyyyMMdd}-{Random.Shared.Next(100, 999)}";
        var session = new AuditSession
        {
            SessionCode = code,
            Title = req.Title.Trim(),
            SessionType = req.SessionType,
            CutoffTimestamp = req.CutoffTimestamp,
            ScopeUnitId = req.ScopeUnitId,
            Status = AuditSessionStatus.IN_PROGRESS,
            CreatedById = actorId
        };

        var assetsQuery = db.Assets.Where(a =>
            a.Status != AssetStatus.LIQUIDATED &&
            a.Status != AssetStatus.DESTROYED &&
            a.Status != AssetStatus.WRITTEN_OFF);

        if (req.ScopeUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(req.ScopeUnitId.Value, ct);
            assetsQuery = assetsQuery.Where(a => subtree.Contains(a.ManagingUnitId));
        }

        var snapshotAssets = await assetsQuery.ToListAsync(ct);

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(session);
            foreach (var a in snapshotAssets)
            {
                db.Add(new AuditItem
                {
                    SessionId = session.Id,
                    AssetId = a.Id,
                    ExpectedLocationId = a.CurrentLocationId ?? a.HomeLocationId,
                    Result = AuditResult.PENDING
                });
            }
            audit.StageLog("AuditSession", session.Id, "CREATE_AUDIT_SESSION", actorId,
                after: new { session.SessionCode, session.SessionType, SnapshotCount = snapshotAssets.Count },
                documentRefNo: session.SessionCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetAuditSessionDetailAsync(session.Id, null, true, ct);
    }

    public async Task<ScanAuditResponse> ScanAuditQrAsync(
        Guid scannerId, Guid? restrictUnitId, bool canSeeStateSecret, Guid sessionId, ScanAuditQrRequest req, CancellationToken ct = default)
    {
        var session = await db.AuditSessions
            .Include(s => s.Items).ThenInclude(i => i.Asset)
            .Include(s => s.Items).ThenInclude(i => i.ActualLocation)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new DomainException("AUDIT_SESSION_NOT_FOUND", "Không tìm thấy đợt kiểm kê.", 404);

        HashSet<Guid>? actorSubtree = null;
        if (restrictUnitId.HasValue)
        {
            actorSubtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (session.ScopeUnitId.HasValue)
            {
                var scopeSubtree = await catalog.GetUnitSubtreeIdsAsync(session.ScopeUnitId.Value, ct);
                if (!actorSubtree.Contains(session.ScopeUnitId.Value) && !scopeSubtree.Contains(restrictUnitId.Value))
                    throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền quét kiểm kê cho đợt của đơn vị khác.", 403);
            }
        }

        if (session.Status == AuditSessionStatus.CLOSED)
            throw new DomainException("AUDIT_CLOSED", "Đợt kiểm kê đã đóng, không thể quét thêm.", 422);

        if (req.ActualLocationId.HasValue && !await db.Locations.AnyAsync(l => l.Id == req.ActualLocationId.Value, ct))
            throw new DomainException("LOCATION_NOT_FOUND", "Không tìm thấy phòng/vị trí kiểm kê thực tế.", 404);

        var qr = req.QrCode.Trim();
        var candidateAssets = await db.Assets
            .Where(a => a.QrCode.Length == qr.Length || a.AssetCode.Length == qr.Length)
            .ToListAsync(ct);
        var asset = candidateAssets.FirstOrDefault(a =>
            string.Equals(a.QrCode, qr, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.AssetCode, qr, StringComparison.OrdinalIgnoreCase));

        if (asset is not null && asset.IsStateSecret && !canSeeStateSecret)
            asset = null; // Uniform unknown-code handling: prevents 200-vs-404 state-secret existence oracle (S2/BR-11)

        if (asset is not null && actorSubtree is not null && !actorSubtree.Contains(asset.ManagingUnitId))
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền quét kiểm kê tài sản thuộc đơn vị khác.", 403);

        AuditItem item;
        string msg;

        if (asset is not null)
        {
            var existing = session.Items.FirstOrDefault(i => i.AssetId == asset.Id);
            if (existing is not null)
            {
                if (existing.AdjustmentStatus == AdjustmentStatus.APPROVED_APPLIED)
                    throw new DomainException("AUDIT_ITEM_APPLIED", "Dòng kiểm kê này đã được duyệt ghi tăng/giảm, không thể quét ghi đè.", 422);

                item = existing;
                var isWrongLoc = req.ActualLocationId.HasValue && item.ExpectedLocationId.HasValue && req.ActualLocationId != item.ExpectedLocationId;
                item.ActualLocationId = req.ActualLocationId ?? item.ExpectedLocationId;
                item.Result = req.ConditionOverride ?? (isWrongLoc ? AuditResult.WRONG_LOCATION : AuditResult.MATCHED);
                item.AdjustmentStatus = item.Result is AuditResult.MISSING or AuditResult.SURPLUS
                    ? AdjustmentStatus.PENDING_APPROVAL
                    : AdjustmentStatus.NONE;
                item.ScannedById = scannerId;
                item.ScannedAt = DateTimeOffset.UtcNow;
                item.Note = req.Note?.Trim();
                msg = item.Result == AuditResult.MATCHED ? $"Khớp sổ: {asset.AssetCode}" : $"Cảnh báo {item.Result}: {asset.AssetCode}";
            }
            else
            {
                // Tài sản có trong DB nhưng ngoài phạm vi đơn vị kiểm kê -> SURPLUS (Thừa tại đơn vị)
                item = new AuditItem
                {
                    SessionId = session.Id,
                    AssetId = asset.Id,
                    ActualLocationId = req.ActualLocationId,
                    Result = AuditResult.SURPLUS,
                    AdjustmentStatus = AdjustmentStatus.PENDING_APPROVAL,
                    ScannedById = scannerId,
                    ScannedAt = DateTimeOffset.UtcNow,
                    Note = req.Note ?? "Tài sản thuộc đơn vị khác / ngoài sổ kiểm kê (Thừa)"
                };
                db.Add(item);
                msg = $"Tài sản THỪA ngoài sổ phạm vi: {asset.AssetCode}";
            }
        }
        else
        {
            // Quét thấy thiết bị hoàn toàn chưa có trên hệ thống -> SURPLUS (Tài sản thừa ngoài sổ sách - Điều 34.3.a)
            item = new AuditItem
            {
                SessionId = session.Id,
                SurplusAssetName = $"Tài sản ngoài sổ ({qr})",
                ActualLocationId = req.ActualLocationId,
                Result = AuditResult.SURPLUS,
                AdjustmentStatus = AdjustmentStatus.PENDING_APPROVAL,
                ScannedById = scannerId,
                ScannedAt = DateTimeOffset.UtcNow,
                Note = req.Note ?? "Phát hiện hiện vật ngoài sổ sách khi kiểm kê"
            };
            db.Add(item);
            msg = $"Ghi nhận tài sản THỪA ngoài sổ sách ({qr}) -> Chờ Phòng Tài chính báo BGH ghi tăng (BR-13)";
        }

        await db.SaveChangesAsync(ct);

        var loaded = await db.AuditItems
            .Include(i => i.Asset).Include(i => i.ExpectedLocation).Include(i => i.ActualLocation)
            .FirstAsync(i => i.Id == item.Id, ct);
        var sessionItemsAfter = await db.AuditItems
            .Include(i => i.Asset)
            .Include(i => i.ActualLocation)
            .Where(i => i.SessionId == sessionId)
            .ToListAsync(ct);
        var scannerUnitsAfter = actorSubtree is null ? null : await GetScannerUnitsAsync(sessionItemsAfter, ct);
        var visibleAfter = FilterAuditItemsForScope(sessionItemsAfter, actorSubtree, canSeeStateSecret, scannerUnitsAfter);
        var matched = visibleAfter.Count(i => i.Result == AuditResult.MATCHED);
        var total = visibleAfter.Count;

        return new ScanAuditResponse(MapAuditItem(loaded), matched, total, msg);
    }

    public async Task<AuditSessionDetailDto> FinalizeScanAndReconcileAsync(Guid actorId, Guid sessionId, CancellationToken ct = default)
    {
        var session = await db.AuditSessions.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new DomainException("AUDIT_SESSION_NOT_FOUND", "Không tìm thấy đợt kiểm kê.", 404);
        if (session.Status != AuditSessionStatus.IN_PROGRESS)
            throw new DomainException("INVALID_AUDIT_STATUS", "Chỉ được chốt quét chuyển đối chiếu khi đợt kiểm kê đang ở trạng thái Đang thực hiện (IN_PROGRESS).", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            foreach (var item in session.Items.Where(i => i.Result == AuditResult.PENDING))
            {
                item.Result = AuditResult.MISSING;
                item.AdjustmentStatus = AdjustmentStatus.PENDING_APPROVAL; // BR-13
            }
            session.Status = AuditSessionStatus.RECONCILING;
            audit.StageLog("AuditSession", session.Id, "FINALIZE_AUDIT_SCAN", actorId,
                after: new { session.SessionCode, MissingCount = session.Items.Count(i => i.Result == AuditResult.MISSING) },
                documentRefNo: session.SessionCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetAuditSessionDetailAsync(sessionId, null, true, ct);
    }

    /// <summary>
    /// BR-13 (Điều 34.3): Duyệt xử lý chênh lệch Thừa (Ghi tăng) / Thiếu (Ghi giảm) bởi Phòng Tài chính & BGH.
    /// </summary>
    public async Task<AuditItemDto> ApproveAuditAdjustmentAsync(Guid actorId, Guid sessionId, Guid itemId, CancellationToken ct = default)
    {
        var sem = AuditSessionLocks.GetOrAdd(sessionId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct);
        try
        {
            var item = await db.AuditItems
                .Include(i => i.Asset).Include(i => i.ExpectedLocation).Include(i => i.ActualLocation)
                .FirstOrDefaultAsync(i => i.Id == itemId && i.SessionId == sessionId, ct)
                ?? throw new DomainException("AUDIT_ITEM_NOT_FOUND", "Không tìm thấy dòng kiểm kê.", 404);

            if (item.AdjustmentStatus != AdjustmentStatus.PENDING_APPROVAL)
                throw new DomainException("NO_PENDING_ADJUSTMENT", "Mục này không có chênh lệch chờ duyệt.", 422);

            await db.ExecuteInTransactionAsync(async token =>
            {
                item.AdjustmentStatus = AdjustmentStatus.APPROVED_APPLIED;
                if (item.Result == AuditResult.MISSING && item.Asset is not null)
                {
                    item.Asset.Status = AssetStatus.WRITTEN_OFF;
                    item.Asset.RemainingValue = 0;
                }
                audit.StageLog("AuditItem", item.Id, "APPROVE_AUDIT_ADJUSTMENT_BR13", actorId,
                    after: new { item.Result, item.AssetId, item.SurplusAssetName, Status = "APPROVED_APPLIED" });
                await db.SaveChangesAsync(token);
            }, ct);

            return MapAuditItem(item);
        }
        finally
        {
            sem.Release();
        }
    }

    /// <summary>
    /// NTU HDSD: Nhập kiểm kê nhanh NHIỀU phiên bản tài sản cùng lúc (Có / Hư hỏng / Thiếu + Ghi chú kiểm kê).
    /// </summary>
    public async Task<BulkUpdateAuditItemsResult> BulkUpdateAuditItemsAsync(
        Guid actorId, Guid? restrictUnitId, bool canSeeStateSecret, Guid sessionId, BulkUpdateAuditItemsRequest req, CancellationToken ct = default)
    {
        var session = await db.AuditSessions
            .Include(s => s.Items).ThenInclude(i => i.Asset)
            .Include(s => s.Items).ThenInclude(i => i.ActualLocation)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new DomainException("AUDIT_SESSION_NOT_FOUND", "Không tìm thấy đợt kiểm kê.", 404);

        HashSet<Guid>? actorSubtree = null;
        if (restrictUnitId.HasValue)
        {
            actorSubtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (session.ScopeUnitId.HasValue)
            {
                var scopeSubtree = await catalog.GetUnitSubtreeIdsAsync(session.ScopeUnitId.Value, ct);
                if (!actorSubtree.Contains(session.ScopeUnitId.Value) && !scopeSubtree.Contains(restrictUnitId.Value))
                    throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền cập nhật kiểm kê của đơn vị khác.", 403);
            }
        }

        if (session.Status == AuditSessionStatus.CLOSED)
            throw new DomainException("AUDIT_CLOSED", "Đợt kiểm kê đã đóng, không thể cập nhật.", 422);

        var idSet = (req.ItemIds ?? []).ToHashSet();
        if (idSet.Count == 0)
            throw new DomainException("AUDIT_EMPTY_SELECTION", "Vui lòng chọn ít nhất 01 dòng tài sản để cập nhật.", 400);

        if (!Enum.IsDefined(req.Result) || req.Result == AuditResult.PENDING)
            throw new DomainException("AUDIT_INVALID_RESULT", "Kết quả kiểm kê phải khác PENDING.", 400);

        var targets = session.Items.Where(i => idSet.Contains(i.Id)).ToList();
        if (targets.Any(i => i.Asset != null && i.Asset.IsStateSecret && !canSeeStateSecret))
            throw new DomainException("AUDIT_ITEM_NOT_FOUND", "Không tìm thấy dòng kiểm kê.", 404);
        if (actorSubtree is not null)
        {
            var scannerUnits = await GetScannerUnitsAsync(targets, ct);
            if (targets.Any(i => !IsAuditItemInUnitSubtree(i, actorSubtree, scannerUnits)))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Một hoặc nhiều tài sản được chọn không thuộc phạm vi đơn vị của bạn.", 403);
        }
        if (targets.Any(i => i.AdjustmentStatus == AdjustmentStatus.APPROVED_APPLIED))
            throw new DomainException("AUDIT_ITEM_APPLIED", "Không thể cập nhật dòng kiểm kê đã được duyệt điều chỉnh ghi tăng/giảm.", 422);
        var noteText = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        var now = DateTimeOffset.UtcNow;

        await db.ExecuteInTransactionAsync(async token =>
        {
            foreach (var item in targets)
            {
                item.Result = req.Result;
                item.ActualLocationId ??= item.ExpectedLocationId;
                item.ScannedById = actorId;
                item.ScannedAt = now;
                if (noteText is not null) item.Note = noteText;
                if (req.Result is AuditResult.MISSING or AuditResult.SURPLUS)
                    item.AdjustmentStatus = AdjustmentStatus.PENDING_APPROVAL;
                else if (item.AdjustmentStatus == AdjustmentStatus.PENDING_APPROVAL)
                    item.AdjustmentStatus = AdjustmentStatus.NONE;
                item.UpdatedAt = now;
            }
            audit.StageLog("AuditSession", session.Id, "BULK_UPDATE_AUDIT_ITEMS", actorId,
                after: new { Count = targets.Count, Result = req.Result.ToString(), Note = noteText },
                documentRefNo: session.SessionCode);
            await db.SaveChangesAsync(token);
        }, ct);

        var detail = await GetAuditSessionDetailAsync(sessionId, restrictUnitId, canSeeStateSecret, ct);
        return new BulkUpdateAuditItemsResult(targets.Count, detail);
    }

    public async Task<AuditSessionDetailDto> UpdateAuditSessionAsync(Guid actorId, Guid id, UpdateAuditSessionRequest req, CancellationToken ct = default)
    {
        var session = await db.AuditSessions.FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new DomainException("AUDIT_SESSION_NOT_FOUND", "Không tìm thấy đợt kiểm kê.", 404);
        if (session.Status == AuditSessionStatus.CLOSED)
            throw new DomainException("AUDIT_CLOSED", "Không thể sửa đợt kiểm kê đã đóng.", 422);

        var before = new { session.Title, session.SessionType, session.CutoffTimestamp };
        await db.ExecuteInTransactionAsync(async token =>
        {
            session.Title = req.Title.Trim();
            session.SessionType = req.SessionType;
            session.CutoffTimestamp = req.CutoffTimestamp;
            session.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("AuditSession", session.Id, "UPDATE_AUDIT_SESSION", actorId,
                before: before, after: new { session.Title, session.SessionType, session.CutoffTimestamp }, documentRefNo: session.SessionCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetAuditSessionDetailAsync(id, null, true, ct);
    }

    public async Task<AuditSessionDetailDto> CloseAuditSessionAsync(Guid actorId, Guid sessionId, CancellationToken ct = default)
    {
        var sem = AuditSessionLocks.GetOrAdd(sessionId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct);
        try
        {
            var session = await db.AuditSessions.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == sessionId, ct)
                ?? throw new DomainException("AUDIT_SESSION_NOT_FOUND", "Không tìm thấy đợt kiểm kê.", 404);

            if (session.Status != AuditSessionStatus.RECONCILING)
                throw new DomainException("AUDIT_NOT_RECONCILING", "Chỉ được đóng sổ đợt kiểm kê đang ở trạng thái Chờ đối chiếu (RECONCILING).", 422);

            var pendingCount = session.Items.Count(i => i.AdjustmentStatus == AdjustmentStatus.PENDING_APPROVAL);
            if (pendingCount > 0)
                throw new DomainException("AUDIT_PENDING_ADJUSTMENTS",
                    $"Còn {pendingCount} mục chênh lệch Thừa/Thiếu chưa được Phòng Tài chính & BGH phê duyệt xử lý (BR-13).", 422);

            await db.ExecuteInTransactionAsync(async token =>
            {
                session.Status = AuditSessionStatus.CLOSED;
                session.ClosedAt = DateTimeOffset.UtcNow;
                session.UpdatedAt = DateTimeOffset.UtcNow;
                audit.StageLog("AuditSession", session.Id, "CLOSE_AUDIT_SESSION", actorId,
                    after: new { session.SessionCode, Status = "CLOSED", session.ClosedAt },
                    documentRefNo: session.SessionCode);
                await db.SaveChangesAsync(token);
            }, ct);

            return await GetAuditSessionDetailAsync(sessionId, null, true, ct);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task DeleteAuditSessionAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var session = await db.AuditSessions.Include(s => s.Items).FirstOrDefaultAsync(s => s.Id == id, ct)
            ?? throw new DomainException("AUDIT_SESSION_NOT_FOUND", "Không tìm thấy đợt kiểm kê.", 404);
        if (session.Status != AuditSessionStatus.IN_PROGRESS)
            throw new DomainException("AUDIT_DELETE_FORBIDDEN", "Chỉ được xóa đợt kiểm kê chưa chốt đối chiếu (IN_PROGRESS).", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.RemoveRange(session.Items.ToList());
            audit.StageLog("AuditSession", session.Id, "DELETE_AUDIT_SESSION", actorId,
                before: new { session.SessionCode, session.Title }, documentRefNo: session.SessionCode);
            db.Remove(session);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    // ===================== WF-09: NHẬT KÝ SỬ DỤNG & CỔNG RA/VÀO =====================
    public async Task<List<AssetUsageLogDto>> ListUsageLogsAsync(
        Guid? assetId, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var q = db.AssetUsageLogs.Include(x => x.Asset).Include(x => x.LoggedBy).AsQueryable();
        if (!canSeeStateSecret) q = q.Where(x => !x.Asset.IsStateSecret);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            q = q.Where(x => subtree.Contains(x.Asset.ManagingUnitId));
        }
        if (assetId.HasValue) q = q.Where(x => x.AssetId == assetId.Value);
        var list = await q.OrderByDescending(x => x.UsageDate).Take(100).ToListAsync(ct);
        return list.Select(x => new AssetUsageLogDto(
            x.Id, x.AssetId, x.Asset.AssetCode, x.Asset.Name,
            x.LoggedBy.FullName, x.UsageDate, x.HoursUsed, x.SessionCount, x.Note)).ToList();
    }

    public async Task<AssetUsageLogDto> CreateUsageLogAsync(
        Guid actorId, Guid? restrictUnitId, bool canSeeStateSecret, CreateUsageLogRequest req, CancellationToken ct = default)
    {
        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == req.AssetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);
        if (asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(asset.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn chỉ được ghi nhật ký sử dụng cho thiết bị thuộc đơn vị mình.", 403);
        }
        var user = await db.Users.FirstAsync(u => u.Id == actorId, ct);

        var log = new AssetUsageLog
        {
            AssetId = asset.Id,
            LoggedById = actorId,
            UsageDate = req.UsageDate,
            HoursUsed = Math.Max(0, req.HoursUsed),
            SessionCount = Math.Max(1, req.SessionCount),
            Note = req.Note?.Trim()
        };
        db.Add(log);
        await db.SaveChangesAsync(ct);

        return new AssetUsageLogDto(log.Id, asset.Id, asset.AssetCode, asset.Name, user.FullName, log.UsageDate, log.HoursUsed, log.SessionCount, log.Note);
    }

    public async Task<AssetUsageLogDto> GetUsageLogDetailAsync(
        Guid id, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var x = await db.AssetUsageLogs.Include(l => l.Asset).Include(l => l.LoggedBy).FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("USAGE_LOG_NOT_FOUND", "Không tìm thấy nhật ký sử dụng.", 404);
        if (x.Asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("USAGE_LOG_NOT_FOUND", "Không tìm thấy nhật ký sử dụng.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(x.Asset.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem nhật ký sử dụng của đơn vị khác.", 403);
        }
        return new AssetUsageLogDto(x.Id, x.AssetId, x.Asset.AssetCode, x.Asset.Name, x.LoggedBy.FullName, x.UsageDate, x.HoursUsed, x.SessionCount, x.Note);
    }

    public async Task<AssetUsageLogDto> UpdateUsageLogAsync(Guid actorId, bool isAdmin, Guid id, UpdateUsageLogRequest req, CancellationToken ct = default)
    {
        var log = await db.AssetUsageLogs.Include(l => l.Asset).Include(l => l.LoggedBy).FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("USAGE_LOG_NOT_FOUND", "Không tìm thấy nhật ký sử dụng.", 404);
        if (!isAdmin && log.LoggedById != actorId)
            throw new DomainException("USAGE_LOG_FORBIDDEN", "Bạn chỉ được chỉnh sửa nhật ký sử dụng do chính mình ghi.", 403);
        var before = new { log.UsageDate, log.HoursUsed, log.SessionCount, log.Note };
        await db.ExecuteInTransactionAsync(async token =>
        {
            log.UsageDate = req.UsageDate;
            log.HoursUsed = Math.Max(0, req.HoursUsed);
            log.SessionCount = Math.Max(1, req.SessionCount);
            log.Note = req.Note?.Trim();
            log.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("AssetUsageLog", log.Id, "UPDATE_USAGE_LOG", actorId, before: before,
                after: new { log.UsageDate, log.HoursUsed, log.SessionCount });
            await db.SaveChangesAsync(token);
        }, ct);
        return new AssetUsageLogDto(log.Id, log.AssetId, log.Asset.AssetCode, log.Asset.Name, log.LoggedBy.FullName, log.UsageDate, log.HoursUsed, log.SessionCount, log.Note);
    }

    public async Task DeleteUsageLogAsync(Guid actorId, bool isAdmin, Guid id, CancellationToken ct = default)
    {
        var log = await db.AssetUsageLogs.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("USAGE_LOG_NOT_FOUND", "Không tìm thấy nhật ký sử dụng.", 404);
        if (!isAdmin && log.LoggedById != actorId)
            throw new DomainException("USAGE_LOG_FORBIDDEN", "Bạn chỉ được xóa nhật ký sử dụng do chính mình ghi.", 403);
        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("AssetUsageLog", log.Id, "DELETE_USAGE_LOG", actorId, before: new { log.AssetId, log.UsageDate, log.HoursUsed });
            db.Remove(log);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<List<AssignableUserDto>> ListCarrierUsersAsync(CancellationToken ct = default)
    {
        return await db.Users
            .Include(u => u.Unit)
            .Where(u => u.IsActive)
            .OrderBy(u => u.Unit.Name)
            .ThenBy(u => u.FullName)
            .Select(u => new AssignableUserDto(u.Id, u.EmployeeCode, u.FullName, u.UnitId, u.Unit.Name))
            .ToListAsync(ct);
    }

    public async Task<List<GatePassLogDto>> ListGatePassesAsync(
        Guid actorId, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var query = db.GatePassLogs
            .Include(g => g.Asset).Include(g => g.CarrierUser).Include(g => g.SecurityUser)
            .AsQueryable();
        if (!canSeeStateSecret) query = query.Where(g => !g.Asset.IsStateSecret);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(g => subtree.Contains(g.Asset.ManagingUnitId) || g.CarrierUserId == actorId);
        }
        var list = await query.OrderByDescending(g => g.CheckedOutAt).Take(100).ToListAsync(ct);
        return list.Select(g => new GatePassLogDto(
            g.Id, g.AssetId, g.Asset.AssetCode, g.Asset.Name,
            g.CarrierUser.FullName, g.SecurityUser.FullName, g.Purpose, g.CheckedOutAt, g.ReturnedAt)).ToList();
    }

    public async Task<GatePassLogDto> CheckOutGateAsync(Guid securityUserId, CreateGatePassRequest req, CancellationToken ct = default)
    {
        var qr = req.QrCode.Trim();
        var candidateAssets = await db.Assets
            .Where(a => a.QrCode.Length == qr.Length || a.AssetCode.Length == qr.Length)
            .ToListAsync(ct);
        var asset = candidateAssets.FirstOrDefault(a =>
            string.Equals(a.QrCode, qr, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a.AssetCode, qr, StringComparison.OrdinalIgnoreCase))
            ?? throw new DomainException("ASSET_NOT_FOUND", $"Không tìm thấy tài sản có mã '{qr}'.", 404);
        if (asset.IsStateSecret)
            throw new DomainException("ASSET_SECRET_FORBIDDEN", "Không được phép lập phiếu ra cổng cho tài sản thuộc diện bí mật nhà nước qua quét QR thường.", 403);
        if (asset.Status is AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF)
            throw new DomainException("GATE_ASSET_CLOSED", $"Tài sản '{asset.AssetCode}' đã thanh lý/tiêu hủy/ghi giảm, không thể lập phiếu ra cổng.", 422);
        var carrier = await db.Users.FirstOrDefaultAsync(u => u.Id == req.CarrierUserId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ mang tài sản.", 404);
        if (!carrier.IsActive)
            throw new DomainException("USER_INACTIVE", "Tài khoản cán bộ mang tài sản đang bị khóa.", 422);
        var sec = await db.Users.FirstAsync(u => u.Id == securityUserId, ct);

        var log = new GatePassLog
        {
            AssetId = asset.Id,
            CarrierUserId = carrier.Id,
            SecurityUserId = securityUserId,
            Purpose = req.Purpose.Trim(),
            CheckedOutAt = DateTimeOffset.UtcNow
        };
        db.Add(log);
        audit.StageLog("GatePassLog", log.Id, "GATE_CHECK_OUT", securityUserId, after: new { asset.AssetCode, Carrier = carrier.EmployeeCode, log.Purpose });
        await db.SaveChangesAsync(ct);

        return new GatePassLogDto(log.Id, asset.Id, asset.AssetCode, asset.Name, carrier.FullName, sec.FullName, log.Purpose, log.CheckedOutAt, null);
    }

    public async Task<GatePassLogDto> CheckInGateAsync(Guid securityUserId, Guid gatePassId, CancellationToken ct = default)
    {
        var log = await db.GatePassLogs.Include(g => g.Asset).Include(g => g.CarrierUser).Include(g => g.SecurityUser)
            .FirstOrDefaultAsync(g => g.Id == gatePassId, ct)
            ?? throw new DomainException("GATE_PASS_NOT_FOUND", "Không tìm thấy phiếu ra cổng.", 404);
        if (log.ReturnedAt is not null)
            throw new DomainException("GATE_PASS_ALREADY_RETURNED", "Phiếu ra cổng này đã được xác nhận mang tài sản trở lại trước đó.", 422);

        log.ReturnedAt = DateTimeOffset.UtcNow;
        audit.StageLog("GatePassLog", log.Id, "GATE_CHECK_IN", securityUserId, after: new { log.Asset.AssetCode, log.ReturnedAt });
        await db.SaveChangesAsync(ct);

        return new GatePassLogDto(log.Id, log.AssetId, log.Asset.AssetCode, log.Asset.Name,
            log.CarrierUser.FullName, log.SecurityUser.FullName, log.Purpose, log.CheckedOutAt, log.ReturnedAt);
    }

    public async Task<GatePassLogDto> GetGatePassDetailAsync(
        Guid id, Guid actorId, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var g = await db.GatePassLogs.Include(x => x.Asset).Include(x => x.CarrierUser).Include(x => x.SecurityUser)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("GATE_PASS_NOT_FOUND", "Không tìm thấy phiếu ra cổng.", 404);
        if (g.Asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("GATE_PASS_NOT_FOUND", "Không tìm thấy phiếu ra cổng.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(g.Asset.ManagingUnitId) && g.CarrierUserId != actorId)
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem phiếu ra cổng của đơn vị khác.", 403);
        }
        return new GatePassLogDto(g.Id, g.AssetId, g.Asset.AssetCode, g.Asset.Name,
            g.CarrierUser.FullName, g.SecurityUser.FullName, g.Purpose, g.CheckedOutAt, g.ReturnedAt);
    }

    public async Task<GatePassLogDto> UpdateGatePassAsync(Guid actorId, Guid id, UpdateGatePassRequest req, CancellationToken ct = default)
    {
        var log = await db.GatePassLogs.Include(g => g.Asset).Include(g => g.CarrierUser).Include(g => g.SecurityUser)
            .FirstOrDefaultAsync(g => g.Id == id, ct)
            ?? throw new DomainException("GATE_PASS_NOT_FOUND", "Không tìm thấy phiếu ra cổng.", 404);
        var carrier = await db.Users.FirstOrDefaultAsync(u => u.Id == req.CarrierUserId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ mang tài sản.", 404);
        if (!carrier.IsActive)
            throw new DomainException("USER_INACTIVE", "Tài khoản cán bộ mang tài sản đang bị khóa.", 422);

        var before = new { Carrier = log.CarrierUser.EmployeeCode, log.Purpose };
        await db.ExecuteInTransactionAsync(async token =>
        {
            log.CarrierUserId = carrier.Id;
            log.Purpose = req.Purpose.Trim();
            log.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("GatePassLog", log.Id, "UPDATE_GATE_PASS", actorId, before: before, after: new { Carrier = carrier.EmployeeCode, log.Purpose });
            await db.SaveChangesAsync(token);
        }, ct);

        return new GatePassLogDto(log.Id, log.AssetId, log.Asset.AssetCode, log.Asset.Name,
            carrier.FullName, log.SecurityUser.FullName, log.Purpose, log.CheckedOutAt, log.ReturnedAt);
    }

    public async Task DeleteGatePassAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var log = await db.GatePassLogs.FirstOrDefaultAsync(g => g.Id == id, ct)
            ?? throw new DomainException("GATE_PASS_NOT_FOUND", "Không tìm thấy phiếu ra cổng.", 404);
        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("GatePassLog", log.Id, "DELETE_GATE_PASS", actorId, before: new { log.AssetId, log.Purpose, log.CheckedOutAt });
            db.Remove(log);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    // ===================== HỒ SƠ KHAI THÁC / CHO THUÊ (BR-05, BR-10, BR-12, BR-18) =====================
    public async Task<List<ExploitationContractDto>> ListContractsAsync(
        Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var query = db.ExploitationContracts.Include(c => c.Asset).AsQueryable();
        if (!canSeeStateSecret) query = query.Where(c => !c.Asset.IsStateSecret);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(c => subtree.Contains(c.Asset.ManagingUnitId));
        }
        var list = await query.OrderByDescending(c => c.CreatedAt).ToListAsync(ct);
        return list.Select(MapContract).ToList();
    }

    public async Task<ExploitationContractDto> CreateContractAsync(Guid actorId, CreateExploitationContractRequest req, CancellationToken ct = default)
    {
        if (!req.HasThreeRequiredDocs)
            throw new DomainException("BR_18_MISSING_PROPOSAL_DOCS",
                "Thiếu 03 hồ sơ bắt buộc của Đề án khai thác (Văn bản đề nghị, Đề án, Hồ sơ liên quan — Điều 22.1 QĐ 686).", 422);

        if (string.IsNullOrWhiteSpace(req.ProposalNo) || string.IsNullOrWhiteSpace(req.ContractNo) || string.IsNullOrWhiteSpace(req.PartnerName))
            throw new DomainException("INVALID_CONTRACT_INPUT", "Số đề án, Số hợp đồng và Tên đối tác là bắt buộc.", 400);

        if (req.ContractValue < 0 || req.CostDepreciation < 0 || req.CostValuationAuction < 0 || req.CostManagement < 0 || req.CostOther < 0)
            throw new DomainException("INVALID_CONTRACT_AMOUNTS", "Giá trị hợp đồng và các khoản chi phí khai thác không được âm.", 400);

        var contractNo = req.ContractNo.Trim();
        var existingContractNos = await db.ExploitationContracts
            .Where(c => c.ContractNo.Length == contractNo.Length)
            .Select(c => c.ContractNo)
            .ToListAsync(ct);
        if (existingContractNos.Any(c => string.Equals(c, contractNo, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("DUPLICATE_CONTRACT_NO", $"Số hợp đồng '{contractNo}' đã tồn tại trên hệ thống.", 409);

        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == req.AssetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.IsUnderLeaseOrJv || asset.Status is AssetStatus.LEASED_OR_JV or AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF or AssetStatus.PENDING_DISPOSAL)
            throw new DomainException("ASSET_INELIGIBLE_FOR_CONTRACT",
                $"Tài sản đang ở trạng thái {asset.Status}, không đủ điều kiện lập hợp đồng khai thác/cho thuê mới.", 422);

        // BR-12 (Điều 21.2.c.iii): Bắt buộc trích đủ khấu hao khi khai thác cho thuê/liên kết
        if (!asset.IsPhysicalInventoryOnly && asset.DepreciationRate <= 0)
            throw new DomainException("BR_12_DEPRECIATION_REQUIRED",
                "Tài sản đưa vào kinh doanh, cho thuê, liên doanh liên kết bắt buộc phải có cấu hình khấu hao hợp lệ (Điều 21.2.c.iii).", 422);

        // BR-10 (Điều 24.3.b): Cho thuê trực tiếp chỉ áp dụng khi < 30 ngày HOẶC < 50 triệu VNĐ
        var durationDays = req.EndDate.DayNumber - req.StartDate.DayNumber;
        if (durationDays <= 0) throw new DomainException("INVALID_DATES", "Ngày kết thúc phải sau ngày bắt đầu.", 400);

        if (req.LeaseMethod == LeaseMethod.DIRECT_LEASE &&
            durationDays >= ExploitationContract.DirectLeaseMaxDays &&
            req.ContractValue >= ExploitationContract.DirectLeaseMaxVnd)
        {
            throw new DomainException("BR_10_AUCTION_REQUIRED",
                "Cho thuê >= 30 ngày VÀ giá trị >= 50 triệu VNĐ bắt buộc phải thực hiện hình thức ĐẤU GIÁ (AUCTION) theo Điều 24.3.b QĐ 686.", 422);
        }

        var entity = new ExploitationContract
        {
            ProposalNo = req.ProposalNo.Trim(),
            ContractNo = contractNo,
            AssetId = asset.Id,
            ParentProposalId = req.ParentProposalId,
            PartnerName = req.PartnerName.Trim(),
            LeaseMethod = req.LeaseMethod,
            StartDate = req.StartDate,
            EndDate = req.EndDate,
            ContractValue = req.ContractValue,
            CostDepreciation = req.CostDepreciation,
            CostValuationAuction = req.CostValuationAuction,
            CostManagement = req.CostManagement,
            CostOther = req.CostOther,
            HasThreeRequiredDocs = true,
            Status = WorkflowStatus.APPROVED
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            asset.IsUnderLeaseOrJv = true; // Kích hoạt khóa chặn điều chuyển BR-05
            asset.Status = AssetStatus.LEASED_OR_JV;
            asset.UsagePurpose = UsagePurpose.COMMERCIAL_LEASE_JV;
            db.Add(entity);
            audit.StageLog("ExploitationContract", entity.Id, "CREATE_EXPLOITATION_CONTRACT", actorId,
                after: new { entity.ContractNo, asset.AssetCode, entity.LeaseMethod, entity.ContractValue },
                documentRefNo: entity.ContractNo);
            await db.SaveChangesAsync(token);
        }, ct);

        var saved = await db.ExploitationContracts.Include(c => c.Asset).FirstAsync(c => c.Id == entity.Id, ct);
        return MapContract(saved);
    }

    public async Task<ExploitationContractDto> ExtendContractAsync(Guid actorId, Guid contractId, ExtendContractRequest req, CancellationToken ct = default)
    {
        var c = await db.ExploitationContracts.Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == contractId, ct)
            ?? throw new DomainException("CONTRACT_NOT_FOUND", "Không tìm thấy hợp đồng.", 404);
        if (c.Status is WorkflowStatus.COMPLETED or WorkflowStatus.CANCELLED)
            throw new DomainException("CONTRACT_CLOSED", "Không thể gia hạn hợp đồng đã thanh lý/đóng hoặc đã hủy.", 422);

        c.ValidateExtension(req.NewEndDate, req.NewContractValue); // BR-10

        await db.ExecuteInTransactionAsync(async token =>
        {
            var oldEnd = c.EndDate;
            c.EndDate = req.NewEndDate;
            c.ContractValue = req.NewContractValue;
            c.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("ExploitationContract", c.Id, "EXTEND_CONTRACT", actorId,
                before: new { EndDate = oldEnd },
                after: new { c.EndDate, c.ContractValue },
                documentRefNo: c.ContractNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return MapContract(c);
    }

    public async Task<ExploitationContractDto> GetContractDetailAsync(
        Guid id, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var c = await db.ExploitationContracts.Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("CONTRACT_NOT_FOUND", "Không tìm thấy hợp đồng khai thác.", 404);
        if (c.Asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("CONTRACT_NOT_FOUND", "Không tìm thấy hợp đồng khai thác.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(c.Asset.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem hợp đồng khai thác của đơn vị khác.", 403);
        }
        return MapContract(c);
    }

    public async Task<ExploitationContractDto> UpdateContractAsync(Guid actorId, Guid id, UpdateExploitationContractRequest req, CancellationToken ct = default)
    {
        var c = await db.ExploitationContracts.Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("CONTRACT_NOT_FOUND", "Không tìm thấy hợp đồng khai thác.", 404);
        if (c.Status is WorkflowStatus.COMPLETED or WorkflowStatus.CANCELLED)
            throw new DomainException("CONTRACT_LOCKED", "Không thể chỉnh sửa hợp đồng đã thanh lý/đóng hoặc đã hủy.", 422);
        if (string.IsNullOrWhiteSpace(req.PartnerName))
            throw new DomainException("INVALID_CONTRACT_INPUT", "Tên đối tác là bắt buộc.", 400);
        if (req.ContractValue < 0 || req.CostDepreciation < 0 || req.CostValuationAuction < 0 || req.CostManagement < 0 || req.CostOther < 0)
            throw new DomainException("INVALID_CONTRACT_AMOUNTS", "Giá trị hợp đồng và các khoản chi phí khai thác không được âm.", 400);

        var durationDays = req.EndDate.DayNumber - req.StartDate.DayNumber;
        if (durationDays <= 0) throw new DomainException("INVALID_DATES", "Ngày kết thúc phải sau ngày bắt đầu.", 400);
        if (req.LeaseMethod == LeaseMethod.DIRECT_LEASE &&
            durationDays >= ExploitationContract.DirectLeaseMaxDays &&
            req.ContractValue >= ExploitationContract.DirectLeaseMaxVnd)
        {
            throw new DomainException("BR_10_AUCTION_REQUIRED",
                "Cho thuê >= 30 ngày VÀ giá trị >= 50 triệu VNĐ bắt buộc phải thực hiện hình thức ĐẤU GIÁ (AUCTION) theo Điều 24.3.b QĐ 686.", 422);
        }

        var before = new { c.PartnerName, c.LeaseMethod, c.StartDate, c.EndDate, c.ContractValue };
        await db.ExecuteInTransactionAsync(async token =>
        {
            c.PartnerName = req.PartnerName.Trim();
            c.LeaseMethod = req.LeaseMethod;
            c.StartDate = req.StartDate;
            c.EndDate = req.EndDate;
            c.ContractValue = req.ContractValue;
            c.CostDepreciation = req.CostDepreciation;
            c.CostValuationAuction = req.CostValuationAuction;
            c.CostManagement = req.CostManagement;
            c.CostOther = req.CostOther;
            c.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("ExploitationContract", c.Id, "UPDATE_EXPLOITATION_CONTRACT", actorId,
                before: before, after: new { c.PartnerName, c.LeaseMethod, c.StartDate, c.EndDate, c.ContractValue }, documentRefNo: c.ContractNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return MapContract(c);
    }

    public async Task<ExploitationContractDto> CloseContractAsync(
        Guid actorId, Guid contractId, CloseContractRequest req, CancellationToken ct = default)
    {
        if (req.LesseeAddedInvestmentValue < 0)
            throw new DomainException("INVALID_ADDED_INVESTMENT", "Giá trị bên thuê đầu tư thêm không được âm.", 400);

        var sem = ContractLocks.GetOrAdd(contractId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct);
        try
        {
            var c = await db.ExploitationContracts.Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == contractId, ct)
                ?? throw new DomainException("CONTRACT_NOT_FOUND", "Không tìm thấy hợp đồng khai thác.", 404);
            if (c.Status is WorkflowStatus.COMPLETED or WorkflowStatus.CANCELLED)
                throw new DomainException("CONTRACT_ALREADY_CLOSED", "Hợp đồng này đã được thanh lý/đóng trước đó.", 422);

            await db.ExecuteInTransactionAsync(async token =>
            {
                c.Status = WorkflowStatus.COMPLETED;
                c.LesseeAddedInvestmentValue = req.LesseeAddedInvestmentValue;
                c.UpdatedAt = DateTimeOffset.UtcNow;

                var otherActive = await db.ExploitationContracts.AnyAsync(
                    x => x.AssetId == c.AssetId && x.Id != c.Id && x.Status != WorkflowStatus.COMPLETED && x.Status != WorkflowStatus.CANCELLED,
                    token);
                if (!otherActive)
                {
                    c.Asset.IsUnderLeaseOrJv = false;
                    if (c.Asset.Status == AssetStatus.LEASED_OR_JV)
                        c.Asset.Status = AssetStatus.IN_USE;
                    c.Asset.UpdatedAt = DateTimeOffset.UtcNow;
                }

                audit.StageLog("ExploitationContract", c.Id, "CLOSE_EXPLOITATION_CONTRACT", actorId,
                    after: new { c.ContractNo, c.Status, c.LesseeAddedInvestmentValue, AssetStatus = c.Asset.Status.ToString() },
                    documentRefNo: c.ContractNo);
                await db.SaveChangesAsync(token);
            }, ct);

            return MapContract(c);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task DeleteContractAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var c = await db.ExploitationContracts.Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("CONTRACT_NOT_FOUND", "Không tìm thấy hợp đồng khai thác.", 404);
        if (c.Status == WorkflowStatus.COMPLETED)
            throw new DomainException("CONTRACT_COMPLETED_LOCKED", "Không thể xóa hợp đồng khai thác đã thanh lý/hoàn tất.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            var otherActive = await db.ExploitationContracts.AnyAsync(
                x => x.AssetId == c.AssetId && x.Id != c.Id && x.Status != WorkflowStatus.COMPLETED && x.Status != WorkflowStatus.CANCELLED,
                token);
            if (!otherActive)
            {
                c.Asset.IsUnderLeaseOrJv = false;
                if (c.Asset.Status == AssetStatus.LEASED_OR_JV)
                    c.Asset.Status = AssetStatus.IN_USE;
                c.Asset.UpdatedAt = DateTimeOffset.UtcNow;
            }
            audit.StageLog("ExploitationContract", c.Id, "DELETE_EXPLOITATION_CONTRACT", actorId,
                before: new { c.ContractNo, c.AssetId, c.PartnerName, c.ContractValue }, documentRefNo: c.ContractNo);
            db.Remove(c);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    private async Task<MaintenanceTicketDto> GetTicketDtoAsync(Guid id, CancellationToken ct)
    {
        var t = await db.MaintenanceTickets
            .Include(x => x.Asset).ThenInclude(a => a.ManagingUnit)
            .Include(x => x.ReportedBy)
            .Include(x => x.AssignedTechnician)
            .FirstAsync(x => x.Id == id, ct);
        var totalCost = await db.MaintenanceTickets.Where(x => x.AssetId == t.AssetId).SumAsync(x => x.ActualCost, ct);
        return MapTicket(t, totalCost);
    }

    private static MaintenanceTicketDto MapTicket(MaintenanceTicket t, decimal cumulativeCost)
    {
        var ineffective = t.Asset.OriginalCost > 0 &&
                          (cumulativeCost > t.Asset.OriginalCost * 0.5m ||
                           (t.Asset.RemainingValue > 0 && cumulativeCost > t.Asset.RemainingValue * 0.7m));
        return new(t.Id, t.FormCode, t.AssetId, t.Asset.AssetCode, t.Asset.Name, t.Asset.ManagingUnit.Name,
            t.MaintenanceType, t.IssueDescription, t.ResolutionNote, t.ActualCost,
            t.IsRecoveryInitiative, t.IsUnrepairable, t.Status, t.ReportedBy.FullName,
            ineffective, t.CreatedAt, t.CompletedAt,
            t.AssignedTechnicianId, t.AssignedTechnician?.FullName,
            t.TechnicianReportNote, t.TechnicianSuggestsUnrepairable, t.TechnicianSubmittedAt);
    }

    private static string? ValidateSafePhotoUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var trimmed = url.Trim();
        if (trimmed.StartsWith("/", StringComparison.Ordinal) && !trimmed.StartsWith("//", StringComparison.Ordinal))
            return trimmed;
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
            (uri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase) || uri.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase)))
            return trimmed;
        throw new DomainException("INVALID_PHOTO_URL", "Đường dẫn ảnh sự cố chỉ chấp nhận HTTP/HTTPS hoặc đường dẫn nội bộ hợp lệ.", 400);
    }

    private static IncidentReportDto MapIncident(IncidentReport i) =>
        new(i.Id, i.ReportNo, i.AssetId, i.Asset.AssetCode, i.Asset.Name, i.Asset.ManagingUnit.Name,
            i.Reporter.FullName, i.IsCrossUnitReport, i.Severity, i.Description, i.PhotoUrl,
            i.IsForceMajeure, i.CompensationType, i.CompensationAmount, i.ReplacementAssetId,
            i.ResolutionNote, i.Status, i.CreatedAt, i.ResolvedAt);

    private static AuditSessionSummaryDto MapSessionSummary(AuditSession s, ICollection<AuditItem>? scopedItems = null)
    {
        var items = scopedItems ?? s.Items;
        return new(s.Id, s.SessionCode, s.Title, s.SessionType, s.CutoffTimestamp,
            s.ScopeUnit?.Name ?? "Toàn Trường Đại học Nha Trang", s.Status,
            items.Count,
            items.Count(i => i.Result == AuditResult.MATCHED),
            items.Count(i => i.Result == AuditResult.WRONG_LOCATION),
            items.Count(i => i.Result == AuditResult.BROKEN),
            items.Count(i => i.Result == AuditResult.MISSING),
            items.Count(i => i.Result == AuditResult.SURPLUS),
            items.Count(i => i.Result == AuditResult.PENDING));
    }

    private static AuditItemDto MapAuditItem(AuditItem i) =>
        new(i.Id, i.AssetId,
            i.Asset?.AssetCode ?? "NGOÀI SỔ",
            i.Asset?.Name ?? i.SurplusAssetName ?? "Tài sản thừa chưa định danh",
            i.ExpectedLocation?.Name, i.ActualLocation?.Name,
            i.Result, i.AdjustmentStatus, i.ScannedAt, i.Note);

    private static ExploitationContractDto MapContract(ExploitationContract c) =>
        new(c.Id, c.ProposalNo, c.ContractNo, c.AssetId, c.Asset.AssetCode, c.Asset.Name,
            c.PartnerName, c.LeaseMethod, c.StartDate, c.EndDate, c.ContractValue,
            c.LesseeAddedInvestmentValue, c.TotalOperatingCosts(), c.NetRevenue(),
            c.HasThreeRequiredDocs, c.Status,
            c.CostDepreciation, c.CostValuationAuction, c.CostManagement, c.CostOther);
}
