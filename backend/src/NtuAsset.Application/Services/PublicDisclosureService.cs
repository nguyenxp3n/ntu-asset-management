using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;

namespace NtuAsset.Application.Services;

/// <summary>
/// Cổng Công khai Tài sản công 2 cấp (Điều 8, 10, 12.9, 37.5 QĐ 686):
/// - BR-11: Lọc cứng tuyệt đối IsStateSecret == false trên mọi mẫu 01-04/CKTS.
/// - BR-21: Hỗ trợ công khai cấp Toàn Trường & cấp Đơn vị trực thuộc hạch toán độc lập.
/// </summary>
public class PublicDisclosureService(
    IAppDbContext db,
    IAuditLogService audit,
    AssetCatalogService catalog)
{
    public async Task<List<PublicDisclosureUnitDto>> ListPublicUnitsAsync(CancellationToken ct = default)
    {
        return await db.OrganizationUnits
            .Where(u => u.IsActive && u.IsIndependentAccounting)
            .OrderBy(u => u.Name)
            .Select(u => new PublicDisclosureUnitDto(u.Id, u.Code, u.Name))
            .ToListAsync(ct);
    }

    public async Task<PublicDisclosureResponse> GetFormAsync(string formCode, int year, Guid? unitId, CancellationToken ct = default)
    {
        var code = formCode.Trim().ToUpperInvariant();
        string scopeTitle = "Toàn Trường Đại học Nha Trang";
        HashSet<Guid>? scopeUnits = null;

        if (unitId.HasValue)
        {
            var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == unitId.Value, ct)
                ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị.", 404);
            if (!unit.CanPublishOwnDisclosure())
                throw new DomainException("BR_21_NOT_INDEPENDENT_UNIT",
                    $"Đơn vị '{unit.Name}' không thuộc diện đơn vị trực thuộc hạch toán độc lập đang hoạt động để tự công khai riêng (Điều 10.3.b).", 422);

            scopeTitle = unit.Name;
            scopeUnits = await catalog.GetUnitSubtreeIdsAsync(unit.Id, ct);
        }

        // BR-11: Bộ lọc cứng không thể bỏ qua — ẩn tuyệt đối tài sản thuộc bí mật nhà nước
        var publicAssetsQuery = db.Assets
            .Include(a => a.Model).ThenInclude(m => m.Category)
            .Include(a => a.ManagingUnit)
            .Where(a => !a.IsStateSecret);

        if (scopeUnits is not null)
            publicAssetsQuery = publicAssetsQuery.Where(a => scopeUnits.Contains(a.ManagingUnitId));

        if (code is "01-CKTS" or "01/CKTS")
        {
            var assets = (await publicAssetsQuery.OrderBy(a => a.AssetCode).ToListAsync(ct))
                .Where(a => (a.PurchaseYear ?? a.PutInUseDate?.Year ?? a.CreatedAt.Year) == year)
                .ToList();
            var rows = assets.Select(a => new Dictionary<string, object?>
            {
                ["MaTaiSan"] = a.AssetCode,
                ["TenTaiSan"] = a.Name,
                ["DanhMuc"] = a.Model.Category.Name,
                ["DonViQuanLy"] = a.ManagingUnit.Name,
                ["NguonHinhThanh"] = a.FundingSource.ToString(),
                ["NguyenGia"] = a.OriginalCost
            }).ToList();
            return new("01/CKTS", "Công khai việc hình thành tài sản công hằng năm", year, scopeTitle, rows.Count, assets.Sum(a => a.OriginalCost), rows);
        }

        if (code is "02-CKTS" or "02/CKTS")
        {
            var assets = (await publicAssetsQuery.OrderBy(a => a.ManagingUnit.Code).ThenBy(a => a.AssetCode).ToListAsync(ct))
                .Where(a => (a.PurchaseYear ?? a.PutInUseDate?.Year ?? a.CreatedAt.Year) <= year)
                .ToList();
            var rows = assets.Select(a => new Dictionary<string, object?>
            {
                ["MaTaiSan"] = a.AssetCode,
                ["TenTaiSan"] = a.Name,
                ["DonViSuDung"] = a.ManagingUnit.Name,
                ["MucDichSuDung"] = a.UsagePurpose.ToString(),
                ["TrangThai"] = a.Status.ToString(),
                ["NguyenGia"] = a.OriginalCost,
                ["GiaTriConLai"] = a.RemainingValue
            }).ToList();
            return new("02/CKTS", "Công khai tình hình sử dụng tài sản công hằng năm", year, scopeTitle, rows.Count, assets.Sum(a => a.RemainingValue), rows);
        }

        if (code is "03-CKTS" or "03/CKTS")
        {
            var disposalsQuery = db.DisposalRequests
                .Include(d => d.Asset).ThenInclude(a => a.ManagingUnit)
                .Where(d => !d.Asset.IsStateSecret); // BR-11
            if (scopeUnits is not null)
                disposalsQuery = disposalsQuery.Where(d => scopeUnits.Contains(d.Asset.ManagingUnitId));

            var disposals = (await disposalsQuery.OrderByDescending(d => d.CreatedAt).ToListAsync(ct))
                .Where(d => (d.CompletedAt?.Year ?? d.CreatedAt.Year) == year)
                .ToList();
            var rows = disposals.Select(d => new Dictionary<string, object?>
            {
                ["SoHoSo"] = d.RequestNo,
                ["MaTaiSan"] = d.Asset.AssetCode,
                ["TenTaiSan"] = d.Asset.Name,
                ["HinhThucXuLy"] = d.Method.ToString(),
                ["TrangThai"] = d.Status.ToString(),
                ["TienThuXuLy"] = d.ProceedsAmount,
                ["ChiPhiXuLy"] = d.ExpenseAmount
            }).ToList();
            return new("03/CKTS", "Công khai tình hình xử lý tài sản công hằng năm", year, scopeTitle, rows.Count, disposals.Sum(d => d.ProceedsAmount), rows);
        }

        if (code is "04-CKTS" or "04/CKTS")
        {
            var contractsQuery = db.ExploitationContracts
                .Include(c => c.Asset).ThenInclude(a => a.ManagingUnit)
                .Where(c => !c.Asset.IsStateSecret); // BR-11
            if (scopeUnits is not null)
                contractsQuery = contractsQuery.Where(c => scopeUnits.Contains(c.Asset.ManagingUnitId));

            var contracts = (await contractsQuery.OrderByDescending(c => c.StartDate).ToListAsync(ct))
                .Where(c => c.StartDate.Year <= year && c.EndDate.Year >= year)
                .ToList();
            var rows = contracts.Select(c => new Dictionary<string, object?>
            {
                ["SoHopDong"] = c.ContractNo,
                ["MaTaiSan"] = c.Asset.AssetCode,
                ["TenTaiSan"] = c.Asset.Name,
                ["DoiTac"] = c.PartnerName,
                ["HinhThuc"] = c.LeaseMethod.ToString(),
                ["DoanhThu"] = c.ContractValue,
                ["TongChiPhiHopLy"] = c.TotalOperatingCosts(),
                ["DoanhThuThuan"] = c.NetRevenue()
            }).ToList();
            return new("04/CKTS", "Công khai tình hình khai thác tài sản công hằng năm", year, scopeTitle, rows.Count, contracts.Sum(c => c.NetRevenue()), rows);
        }

        throw new DomainException("INVALID_CKTS_FORM", "Mã biểu mẫu công khai phải là 01-CKTS, 02-CKTS, 03-CKTS hoặc 04-CKTS.", 400);
    }

    public async Task<List<RegulationDocumentDto>> ListRegulationsAsync(CancellationToken ct = default)
    {
        var list = await db.RegulationDocuments.OrderByDescending(r => r.IssuedDate).ToListAsync(ct);
        return list.Select(r => new RegulationDocumentDto(r.Id, r.DocNumber, r.Title, r.Category, r.IssuedDate, r.Summary, r.FileUrl)).ToList();
    }

    public async Task<RegulationDocumentDto> GetRegulationDetailAsync(Guid id, CancellationToken ct = default)
    {
        var r = await db.RegulationDocuments.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("REGULATION_NOT_FOUND", "Không tìm thấy văn bản quy định.", 404);
        return new RegulationDocumentDto(r.Id, r.DocNumber, r.Title, r.Category, r.IssuedDate, r.Summary, r.FileUrl);
    }

    public async Task<RegulationDocumentDto> CreateRegulationAsync(Guid actorId, CreateRegulationRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.DocNumber) || string.IsNullOrWhiteSpace(req.Title))
            throw new DomainException("REGULATION_INVALID", "Số hiệu văn bản và Tiêu đề là bắt buộc.", 400);

        var docNo = req.DocNumber.Trim();
        var docCandidates = await db.RegulationDocuments
            .Where(r => r.DocNumber.Length == docNo.Length)
            .Select(r => r.DocNumber)
            .ToListAsync(ct);
        if (docCandidates.Any(c => string.Equals(c, docNo, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("DUPLICATE_REGULATION_DOC", $"Số hiệu văn bản '{docNo}' đã tồn tại.", 409);

        var entity = new RegulationDocument
        {
            DocNumber = docNo,
            Title = req.Title.Trim(),
            Category = req.Category.Trim(),
            IssuedDate = req.IssuedDate,
            Summary = req.Summary.Trim(),
            FileUrl = ValidateOptionalSafeFileUrl(req.FileUrl)
        };
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(entity);
            audit.StageLog("RegulationDocument", entity.Id, "CREATE_REGULATION", actorId,
                after: new { entity.DocNumber, entity.Title, entity.Category }, documentRefNo: entity.DocNumber);
            await db.SaveChangesAsync(token);
        }, ct);

        return new RegulationDocumentDto(entity.Id, entity.DocNumber, entity.Title, entity.Category, entity.IssuedDate, entity.Summary, entity.FileUrl);
    }

    public async Task<RegulationDocumentDto> UpdateRegulationAsync(Guid actorId, Guid id, UpdateRegulationRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.DocNumber) || string.IsNullOrWhiteSpace(req.Title))
            throw new DomainException("REGULATION_INVALID", "Số hiệu văn bản và Tiêu đề là bắt buộc.", 400);

        var entity = await db.RegulationDocuments.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("REGULATION_NOT_FOUND", "Không tìm thấy văn bản quy định.", 404);

        var docNo = req.DocNumber.Trim();
        var docCandidates = await db.RegulationDocuments
            .Where(r => r.Id != id && r.DocNumber.Length == docNo.Length)
            .Select(r => r.DocNumber)
            .ToListAsync(ct);
        if (docCandidates.Any(c => string.Equals(c, docNo, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("DUPLICATE_REGULATION_DOC", $"Số hiệu văn bản '{docNo}' đã tồn tại.", 409);

        var before = new { entity.DocNumber, entity.Title, entity.Category, entity.IssuedDate };
        await db.ExecuteInTransactionAsync(async token =>
        {
            entity.DocNumber = docNo;
            entity.Title = req.Title.Trim();
            entity.Category = req.Category.Trim();
            entity.IssuedDate = req.IssuedDate;
            entity.Summary = req.Summary.Trim();
            entity.FileUrl = ValidateOptionalSafeFileUrl(req.FileUrl);
            entity.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("RegulationDocument", entity.Id, "UPDATE_REGULATION", actorId,
                before: before, after: new { entity.DocNumber, entity.Title, entity.Category }, documentRefNo: entity.DocNumber);
            await db.SaveChangesAsync(token);
        }, ct);

        return new RegulationDocumentDto(entity.Id, entity.DocNumber, entity.Title, entity.Category, entity.IssuedDate, entity.Summary, entity.FileUrl);
    }

    public async Task DeleteRegulationAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var entity = await db.RegulationDocuments.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("REGULATION_NOT_FOUND", "Không tìm thấy văn bản quy định.", 404);
        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("RegulationDocument", entity.Id, "DELETE_REGULATION", actorId,
                before: new { entity.DocNumber, entity.Title }, documentRefNo: entity.DocNumber);
            db.Remove(entity);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<List<FeedbackSuggestionDto>> ListFeedbacksAsync(Guid? restrictToUserId = null, CancellationToken ct = default)
    {
        var query = db.FeedbackSuggestions.Include(f => f.SubmittedBy).AsQueryable();
        if (restrictToUserId.HasValue)
            query = query.Where(f => f.SubmittedById == restrictToUserId.Value);
        var list = await query.OrderByDescending(f => f.CreatedAt).ToListAsync(ct);
        return list.Select(f => new FeedbackSuggestionDto(
            f.Id, f.SubmittedBy.FullName, f.SubmittedBy.EmployeeCode, f.Subject, f.Content,
            f.Status, f.ResponseNote, f.CreatedAt, f.RespondedAt)).ToList();
    }

    public async Task<FeedbackSuggestionDto> GetFeedbackDetailAsync(Guid id, Guid? restrictToUserId = null, CancellationToken ct = default)
    {
        var f = await db.FeedbackSuggestions.Include(x => x.SubmittedBy).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("FEEDBACK_NOT_FOUND", "Không tìm thấy kiến nghị.", 404);
        if (restrictToUserId.HasValue && f.SubmittedById != restrictToUserId.Value)
            throw new DomainException("FEEDBACK_FORBIDDEN", "Bạn chỉ được xem kiến nghị do chính mình gửi.", 403);
        return new FeedbackSuggestionDto(f.Id, f.SubmittedBy.FullName, f.SubmittedBy.EmployeeCode,
            f.Subject, f.Content, f.Status, f.ResponseNote, f.CreatedAt, f.RespondedAt);
    }

    private static string? ValidateOptionalSafeFileUrl(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("/", StringComparison.Ordinal) && !trimmed.StartsWith("//", StringComparison.Ordinal))
            return trimmed;
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            return trimmed;
        throw new DomainException("INVALID_FILE_URL", "Đường dẫn văn bản chỉ chấp nhận http://, https:// hoặc đường dẫn tương đối bắt đầu bằng '/'.", 400);
    }

    public async Task<FeedbackSuggestionDto> UpdateFeedbackAsync(Guid actorId, bool isAdmin, Guid id, UpdateFeedbackRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Subject) || string.IsNullOrWhiteSpace(req.Content))
            throw new DomainException("FEEDBACK_INVALID", "Tiêu đề và nội dung kiến nghị không được để trống.", 400);

        var fb = await db.FeedbackSuggestions.Include(f => f.SubmittedBy).FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw new DomainException("FEEDBACK_NOT_FOUND", "Không tìm thấy kiến nghị.", 404);
        if (!isAdmin && fb.SubmittedById != actorId)
            throw new DomainException("FEEDBACK_FORBIDDEN", "Bạn chỉ được sửa kiến nghị do chính mình gửi.", 403);
        if (fb.Status == "RESPONDED")
            throw new DomainException("FEEDBACK_LOCKED", "Không thể sửa kiến nghị đã được Nhà trường phản hồi.", 422);

        fb.Subject = req.Subject.Trim();
        fb.Content = req.Content.Trim();
        fb.UpdatedAt = DateTimeOffset.UtcNow;
        audit.StageLog("FeedbackSuggestion", fb.Id, "UPDATE_FEEDBACK", actorId, after: new { fb.Subject });
        await db.SaveChangesAsync(ct);

        return new FeedbackSuggestionDto(fb.Id, fb.SubmittedBy.FullName, fb.SubmittedBy.EmployeeCode,
            fb.Subject, fb.Content, fb.Status, fb.ResponseNote, fb.CreatedAt, fb.RespondedAt);
    }

    public async Task DeleteFeedbackAsync(Guid actorId, bool isAdmin, Guid id, CancellationToken ct = default)
    {
        var fb = await db.FeedbackSuggestions.FirstOrDefaultAsync(f => f.Id == id, ct)
            ?? throw new DomainException("FEEDBACK_NOT_FOUND", "Không tìm thấy kiến nghị.", 404);
        if (!isAdmin && fb.SubmittedById != actorId)
            throw new DomainException("FEEDBACK_FORBIDDEN", "Bạn chỉ được xóa kiến nghị do chính mình gửi.", 403);
        if (!isAdmin && fb.Status == "RESPONDED")
            throw new DomainException("FEEDBACK_LOCKED", "Không thể xóa kiến nghị đã được phản hồi.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("FeedbackSuggestion", fb.Id, "DELETE_FEEDBACK", actorId, before: new { fb.Subject, fb.Status });
            db.Remove(fb);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<FeedbackSuggestionDto> SubmitFeedbackAsync(Guid userId, CreateFeedbackRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Subject) || string.IsNullOrWhiteSpace(req.Content))
            throw new DomainException("FEEDBACK_INVALID", "Tiêu đề và nội dung kiến nghị không được để trống.", 400);

        var user = await db.Users.FirstAsync(u => u.Id == userId, ct);
        var fb = new FeedbackSuggestion
        {
            SubmittedById = userId,
            Subject = req.Subject.Trim(),
            Content = req.Content.Trim(),
            Status = "RECEIVED"
        };
        db.Add(fb);
        audit.StageLog("FeedbackSuggestion", fb.Id, "SUBMIT_SUPERVISION_FEEDBACK", userId, after: new { fb.Subject });
        await db.SaveChangesAsync(ct);

        return new FeedbackSuggestionDto(fb.Id, user.FullName, user.EmployeeCode, fb.Subject, fb.Content, fb.Status, null, fb.CreatedAt, null);
    }

    public async Task<FeedbackSuggestionDto> RespondFeedbackAsync(Guid adminId, Guid feedbackId, RespondFeedbackRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.ResponseNote))
            throw new DomainException("FEEDBACK_RESPONSE_REQUIRED", "Nội dung phản hồi kiến nghị không được để trống.", 400);

        var fb = await db.FeedbackSuggestions.Include(f => f.SubmittedBy).FirstOrDefaultAsync(f => f.Id == feedbackId, ct)
            ?? throw new DomainException("FEEDBACK_NOT_FOUND", "Không tìm thấy kiến nghị.", 404);

        fb.ResponseNote = req.ResponseNote.Trim();
        fb.Status = "RESPONDED";
        fb.RespondedAt = DateTimeOffset.UtcNow;
        audit.StageLog("FeedbackSuggestion", fb.Id, "RESPOND_FEEDBACK", adminId, after: new { fb.Subject, fb.Status });
        await db.SaveChangesAsync(ct);

        return new FeedbackSuggestionDto(fb.Id, fb.SubmittedBy.FullName, fb.SubmittedBy.EmployeeCode,
            fb.Subject, fb.Content, fb.Status, fb.ResponseNote, fb.CreatedAt, fb.RespondedAt);
    }
}
