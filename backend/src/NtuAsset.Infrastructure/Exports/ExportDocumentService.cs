using ClosedXML.Excel;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NtuAsset.Infrastructure.Exports;

public class ExportDocumentService : IExportDocumentService
{
    private static readonly TimeZoneInfo VietnamTimeZone = ResolveVietnamTimeZone();
    private static readonly string PdfFontFamily = OperatingSystem.IsWindows() ? "Arial" : "DejaVu Sans";

    static ExportDocumentService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = true;
    }

    private static string SafeExcelText(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var first = value[0];
        return first is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
    }

    private static TimeZoneInfo ResolveVietnamTimeZone()
    {
        foreach (var id in new[] { "SE Asia Standard Time", "Asia/Ho_Chi_Minh" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.CreateCustomTimeZone("ICT", TimeSpan.FromHours(7), "Indochina Time", "Indochina Time");
    }

    private static DateTimeOffset ToVietnamTime(DateTimeOffset value)
        => TimeZoneInfo.ConvertTime(value, VietnamTimeZone);

    private static DateTimeOffset NowVietnam()
        => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, VietnamTimeZone);

    private static readonly Dictionary<string, string> HeaderLabelsVi = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MaTaiSan"] = "Mã tài sản",
        ["TenTaiSan"] = "Tên tài sản",
        ["DanhMuc"] = "Danh mục",
        ["DonViQuanLy"] = "Đơn vị quản lý",
        ["DonViSuDung"] = "Đơn vị sử dụng",
        ["NguonHinhThanh"] = "Nguồn hình thành",
        ["MucDichSuDung"] = "Mục đích sử dụng",
        ["TrangThai"] = "Trạng thái",
        ["NguyenGia"] = "Nguyên giá (VNĐ)",
        ["GiaTriConLai"] = "Giá trị còn lại (VNĐ)",
        ["SoHoSo"] = "Số hồ sơ",
        ["HinhThucXuLy"] = "Hình thức xử lý",
        ["TienThuXuLy"] = "Tiền thu xử lý (VNĐ)",
        ["ChiPhiXuLy"] = "Chi phí xử lý (VNĐ)",
        ["SoHopDong"] = "Số hợp đồng",
        ["DoiTac"] = "Đối tác khai thác",
        ["HinhThuc"] = "Hình thức cho thuê",
        ["DoanhThu"] = "Doanh thu (VNĐ)",
        ["TongChiPhiHopLy"] = "Tổng chi phí hợp lý (VNĐ)",
        ["DoanhThuThuan"] = "Doanh thu thuần (VNĐ)"
    };

    private static readonly Dictionary<string, string> ValueLabelsVi = new(StringComparer.OrdinalIgnoreCase)
    {
        ["STATE_ASSIGNED"] = "Nhà nước giao",
        ["INVESTMENT_PURCHASE"] = "Đầu tư / Mua sắm NSNN & Quỹ",
        ["SPONSORSHIP_DONATION_JV"] = "Viện trợ / Tài trợ / Biếu tặng",
        ["SCIENCE_TECH_PROJECT"] = "Nhiệm vụ KH&CN (Đề tài NCKH)",
        ["DIRECT_MISSION"] = "Phục vụ trực tiếp GD-ĐT / NCKH",
        ["AUXILIARY_SUPPORT"] = "Hoạt động phụ trợ trực tiếp",
        ["COMMERCIAL_LEASE_JV"] = "Khai thác / Cho thuê / Liên kết",
        ["IN_STOCK"] = "Trong kho",
        ["IN_USE"] = "Đang sử dụng",
        ["UNDER_MAINTENANCE"] = "Đang bảo trì",
        ["LEASED_OR_JV"] = "Đang cho thuê / Liên kết",
        ["RECLAIMED"] = "Đã thu hồi",
        ["PENDING_DISPOSAL"] = "Chờ thanh lý",
        ["LIQUIDATED"] = "Đã thanh lý",
        ["DESTROYED"] = "Đã tiêu hủy",
        ["LOST_OR_DAMAGED"] = "Báo mất / Hủy hoại",
        ["WRITTEN_OFF"] = "Đã ghi giảm",
        ["DEMOLISH_DESTROY"] = "Phá dỡ / Hủy bỏ",
        ["SALE_AUCTION"] = "Bán đấu giá",
        ["SALE_DIRECT"] = "Bán trực tiếp",
        ["DESTROY_CONFIDENTIAL"] = "Tiêu hủy (Bí mật NN / Môi trường)",
        ["DIRECT_LEASE"] = "Cho thuê trực tiếp",
        ["AUCTION"] = "Đấu giá cho thuê",
        ["PENDING_REVIEW"] = "Chờ thẩm định",
        ["PENDING_APPROVAL"] = "Chờ Hiệu trưởng duyệt",
        ["PENDING_MOET_APPROVAL"] = "Chờ Bộ GD&ĐT duyệt",
        ["APPROVED"] = "Đã phê duyệt",
        ["REJECTED"] = "Từ chối",
        ["COMPLETED"] = "Hoàn tất",
        ["PENDING"] = "Chưa quét",
        ["MATCHED"] = "Khớp sổ",
        ["WRONG_LOCATION"] = "Sai vị trí",
        ["BROKEN"] = "Hư hỏng",
        ["UNUSED"] = "Không sử dụng",
        ["MISSING"] = "Thiếu so với sổ",
        ["SURPLUS"] = "Thừa ngoài sổ"
    };

    private static string ViHeader(string key) => HeaderLabelsVi.TryGetValue(key, out var lbl) ? lbl : key;

    private static string ViValue(object? val)
    {
        if (val is null) return "—";
        if (val is decimal d) return $"{d:N0} ₫";
        var s = val.ToString() ?? "";
        return ValueLabelsVi.TryGetValue(s, out var mapped) ? mapped : s;
    }

    public byte[] ExportPublicDisclosureExcel(string formCode, int year, string scopeTitle, List<Dictionary<string, object?>> rows)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add(formCode.Replace("/", "_"));

        ws.Cell(1, 1).Value = "BỘ GIÁO DỤC VÀ ĐÀO TẠO — TRƯỜNG ĐẠI HỌC NHA TRANG";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Value = $"BIỂU MẪU {formCode} (BAN HÀNH KÈM QĐ 686/QĐ-ĐHNT) — NĂM {year}";
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#0B3D91");
        ws.Cell(3, 1).Value = SafeExcelText($"Phạm vi công khai: {scopeTitle} (Đã lọc ẩn tuyệt đối tài sản bí mật nhà nước - Điều 8.1)");

        var headers = rows.Count > 0 ? rows[0].Keys.ToList() : new List<string> { "Thông báo" };
        for (var i = 0; i < headers.Count; i++)
        {
            var cell = ws.Cell(5, i + 1);
            cell.Value = ViHeader(headers[i]);
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
            cell.Style.Font.FontColor = XLColor.White;
        }

        if (rows.Count == 0)
        {
            ws.Cell(6, 1).Value = "Không có dữ liệu phát sinh trong kỳ.";
        }
        else
        {
            for (var r = 0; r < rows.Count; r++)
            {
                for (var c = 0; c < headers.Count; c++)
                {
                    var val = rows[r].GetValueOrDefault(headers[c]);
                    var cell = ws.Cell(6 + r, c + 1);
                    if (val is decimal dec)
                    {
                        cell.Value = dec;
                        cell.Style.NumberFormat.Format = "#,##0";
                    }
                    else
                    {
                        cell.Value = SafeExcelText(ViValue(val));
                    }
                }
            }
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportPublicDisclosurePdf(string formCode, int year, string scopeTitle, List<Dictionary<string, object?>> rows)
    {
        var headers = rows.Count > 0 ? rows[0].Keys.ToList() : new List<string> { "Thông báo" };

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontFamily(PdfFontFamily).FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("BỘ GIÁO DỤC VÀ ĐÀO TẠO").Bold().FontSize(9);
                            c.Item().Text("TRƯỜNG ĐẠI HỌC NHA TRANG").Bold().FontSize(10).FontColor("#0B3D91");
                        });
                        row.RelativeItem().AlignRight().Column(c =>
                        {
                            c.Item().AlignRight().Text("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM").Bold().FontSize(9);
                            c.Item().AlignRight().Text("Độc lập - Tự do - Hạnh phúc").Italic().FontSize(9);
                        });
                    });
                    col.Item().PaddingTop(8).AlignCenter().Text($"CÔNG KHAI TÀI SẢN CÔNG — BIỂU MẪU {formCode} (NĂM {year})").Bold().FontSize(12);
                    col.Item().AlignCenter().Text($"Phạm vi: {scopeTitle} · Ban hành theo QĐ số 686/QĐ-ĐHNT ngày 11/05/2026").FontSize(8).FontColor(Colors.Grey.Darken1);
                    col.Item().PaddingBottom(8);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        for (var i = 0; i < headers.Count; i++) cols.RelativeColumn();
                    });

                    table.Header(h =>
                    {
                        foreach (var head in headers)
                        {
                            h.Cell().Background("#0B3D91").Padding(5).Text(ViHeader(head)).FontColor(Colors.White).Bold().FontSize(8);
                        }
                    });

                    if (rows.Count == 0)
                    {
                        table.Cell().ColumnSpan((uint)headers.Count).Padding(8).Text("Không có dữ liệu công khai phát sinh trong kỳ.");
                    }
                    else
                    {
                        foreach (var row in rows)
                        {
                            foreach (var head in headers)
                            {
                                var val = row.GetValueOrDefault(head);
                                table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(ViValue(val)).FontSize(8);
                            }
                        }
                    }
                });

                page.Footer().AlignRight().Text(t =>
                {
                    t.Span("Hệ thống Quản lý Tài sản công ĐH Nha Trang · Trang ");
                    t.CurrentPageNumber();
                    t.Span(" / ");
                    t.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    public byte[] ExportMaintenanceForm01Pdf(
        string formCode, string assetCode, string assetName, string unitName,
        string reporterName, string issueDescription, decimal actualCost, string status, DateTimeOffset createdAt)
    {
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontFamily(PdfFontFamily).FontSize(11));

                page.Content().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("TRƯỜNG ĐẠI HỌC NHA TRANG").Bold();
                            c.Item().Text($"Đơn vị: {unitName}").FontSize(10);
                        });
                        row.RelativeItem().AlignRight().Column(c =>
                        {
                            c.Item().AlignRight().Text("Biểu mẫu số 01/BTBDSC").Bold().FontSize(10);
                            c.Item().AlignRight().Text("(Kèm theo QĐ 686/QĐ-ĐHNT)").Italic().FontSize(9);
                        });
                    });

                    col.Item().PaddingVertical(16).AlignCenter().Text("PHIẾU ĐỀ NGHỊ BẢO TRÌ, BẢO DƯỠNG, SỬA CHỮA THIẾT BỊ").Bold().FontSize(13).FontColor("#0B3D91");
                    col.Item().Text($"Số phiếu: {formCode}").Bold();
                    col.Item().Text($"Ngày lập: {ToVietnamTime(createdAt):dd/MM/yyyy HH:mm}");
                    col.Item().Text($"Người đề nghị: {reporterName}");
                    col.Item().PaddingTop(8).Text($"Mã tài sản: {assetCode}").Bold();
                    col.Item().Text($"Tên thiết bị: {assetName}");
                    col.Item().PaddingTop(8).Text("Mô tả tình trạng hư hỏng / yêu cầu sửa chữa:").Bold();
                    col.Item().Border(0.5f).BorderColor(Colors.Grey.Medium).Padding(8).Text(issueDescription);
                    col.Item().PaddingTop(8).Text($"Trạng thái xử lý: {ViValue(status)}");
                    col.Item().Text($"Chi phí sửa chữa thực tế: {actualCost:N0} VNĐ");

                    col.Item().PaddingTop(36).Row(sig =>
                    {
                        sig.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("TRƯỞNG ĐƠN VỊ ĐỀ NGHỊ").Bold().FontSize(10);
                            c.Item().AlignCenter().Text("(Ký, ghi rõ họ tên)").Italic().FontSize(9);
                        });
                        sig.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().AlignCenter().Text("PHÒNG HẠ TẦNG & CNTT").Bold().FontSize(10);
                            c.Item().AlignCenter().Text("(Kiểm tra hiện trạng & xác nhận)").Italic().FontSize(9);
                        });
                    });
                });
            });
        }).GeneratePdf();
    }

    public byte[] ExportAuditSessionPdf(
        string sessionCode, string title, DateTimeOffset cutoff,
        int total, int matched, int wrongLoc, int broken, int missing, int surplus,
        List<(string Code, string Name, string ExpectedLoc, string Result, string Note)> items)
    {
        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(24);
                page.DefaultTextStyle(x => x.FontFamily(PdfFontFamily).FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().AlignCenter().Text("BIÊN BẢN KIỂM KÊ TÀI SẢN CÔNG — TRƯỜNG ĐẠI HỌC NHA TRANG").Bold().FontSize(13).FontColor("#0B3D91");
                    col.Item().AlignCenter().Text($"{title} ({sessionCode}) · Thời điểm chốt sổ: {ToVietnamTime(cutoff):HH:mm dd/MM/yyyy} (Điều 34 QĐ 686)").FontSize(9);
                    col.Item().PaddingVertical(6).Text($"Tổng sổ: {total} | Khớp sổ: {matched} | Sai vị trí: {wrongLoc} | Hư hỏng: {broken} | Thiếu: {missing} | Thừa: {surplus}").Bold();
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(110);
                        c.RelativeColumn(2);
                        c.RelativeColumn(1.5f);
                        c.ConstantColumn(105);
                        c.RelativeColumn(1.5f);
                    });

                    table.Header(h =>
                    {
                        foreach (var colName in new[] { "Mã tài sản", "Tên tài sản", "Vị trí sổ sách", "Kết quả đối chiếu", "Ghi chú" })
                            h.Cell().Background("#0B3D91").Padding(5).Text(colName).FontColor(Colors.White).Bold();
                    });

                    foreach (var it in items)
                    {
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(it.Code);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(it.Name);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(it.ExpectedLoc);
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(ViValue(it.Result)).Bold();
                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(it.Note);
                    }
                });
            });
        }).GeneratePdf();
    }

    public byte[] ExportQuarterlyReportExcel(DashboardOverviewDto overview)
    {
        using var wb = new XLWorkbook();

        // Sheet 1: Biến động tài sản theo Quý (Điều 13.5 QĐ 686)
        var ws1 = wb.Worksheets.Add("BienDong_Quy");
        ws1.Cell(1, 1).Value = "BỘ GIÁO DỤC VÀ ĐÀO TẠO — TRƯỜNG ĐẠI HỌC NHA TRANG";
        ws1.Cell(1, 1).Style.Font.Bold = true;
        ws1.Cell(2, 1).Value = $"BÁO CÁO BIẾN ĐỘNG TÀI SẢN CÔNG HẰNG QUÝ — NĂM {overview.Year} (ĐIỀU 13.5 QĐ 686/QĐ-ĐHNT)";
        ws1.Cell(2, 1).Style.Font.Bold = true;
        ws1.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#0B3D91");
        ws1.Cell(3, 1).Value = $"Tổng số tài sản: {overview.TotalAssets} | Tổng nguyên giá: {overview.TotalOriginalCost:N0} ₫ | Giá trị còn lại: {overview.TotalRemainingValue:N0} ₫";

        string[] qHeaders = [
            "Kỳ báo cáo", "TS ghi tăng (SL)", "Giá trị ghi tăng (VNĐ)", "Điều chuyển hoàn tất",
            "Thanh lý hoàn tất", "Tiền thu thanh lý (VNĐ)", "Phiếu bảo trì", "Chi phí bảo trì (VNĐ)",
            "Hợp đồng khai thác", "Doanh thu thuần (VNĐ)"
        ];
        for (var i = 0; i < qHeaders.Length; i++)
        {
            var c = ws1.Cell(5, i + 1);
            c.Value = qHeaders[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
            c.Style.Font.FontColor = XLColor.White;
        }

        var rowsToPrint = overview.SelectedQuarter.HasValue
            ? overview.QuarterlyVariations.Where(q => q.Quarter == overview.SelectedQuarter.Value).ToList()
            : overview.QuarterlyVariations;

        for (var r = 0; r < rowsToPrint.Count; r++)
        {
            var q = rowsToPrint[r];
            var rowIdx = 6 + r;
            ws1.Cell(rowIdx, 1).Value = q.QuarterLabel;
            ws1.Cell(rowIdx, 2).Value = q.NewAssetsCount;
            ws1.Cell(rowIdx, 3).Value = q.NewAssetsValue;
            ws1.Cell(rowIdx, 4).Value = q.TransfersCompletedCount;
            ws1.Cell(rowIdx, 5).Value = q.DisposalsCompletedCount;
            ws1.Cell(rowIdx, 6).Value = q.DisposalProceeds;
            ws1.Cell(rowIdx, 7).Value = q.MaintenanceCount;
            ws1.Cell(rowIdx, 8).Value = q.MaintenanceCost;
            ws1.Cell(rowIdx, 9).Value = q.ContractsCount;
            ws1.Cell(rowIdx, 10).Value = q.ExploitationNetRevenue;
            foreach (var col in new[] { 3, 6, 8, 10 })
                ws1.Cell(rowIdx, col).Style.NumberFormat.Format = "#,##0";
        }
        ws1.Columns().AdjustToContents();

        // Sheet 2: Phân bổ theo Đơn vị
        var ws2 = wb.Worksheets.Add("PhanBo_DonVi");
        ws2.Cell(1, 1).Value = $"PHÂN BỔ TÀI SẢN CÔNG THEO ĐƠN VỊ — NĂM {overview.Year}";
        ws2.Cell(1, 1).Style.Font.Bold = true;
        string[] uHeaders = ["Mã đơn vị", "Tên đơn vị quản lý", "Số lượng tài sản", "Tổng nguyên giá (VNĐ)", "Giá trị còn lại (VNĐ)"];
        for (var i = 0; i < uHeaders.Length; i++)
        {
            var c = ws2.Cell(3, i + 1);
            c.Value = uHeaders[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
            c.Style.Font.FontColor = XLColor.White;
        }
        for (var r = 0; r < overview.ByUnit.Count; r++)
        {
            var u = overview.ByUnit[r];
            ws2.Cell(4 + r, 1).Value = SafeExcelText(u.Key);
            ws2.Cell(4 + r, 2).Value = SafeExcelText(u.Label);
            ws2.Cell(4 + r, 3).Value = u.Count;
            ws2.Cell(4 + r, 4).Value = u.OriginalCost;
            ws2.Cell(4 + r, 5).Value = u.RemainingValue;
            ws2.Cell(4 + r, 4).Style.NumberFormat.Format = "#,##0";
            ws2.Cell(4 + r, 5).Style.NumberFormat.Format = "#,##0";
        }
        ws2.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportPartyCommitteeReportPdf(DashboardOverviewDto overview, SmartAlertsResponse alerts)
    {
        var periodTitle = overview.SelectedQuarter.HasValue
            ? $"QUÝ {overview.SelectedQuarter.Value} NĂM {overview.Year}"
            : $"NĂM {overview.Year}";

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.DefaultTextStyle(x => x.FontFamily(PdfFontFamily).FontSize(9.5f));

                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("ĐẢNG ỦY — BAN GIÁM HIỆU").Bold().FontSize(9.5f);
                            c.Item().Text("TRƯỜNG ĐẠI HỌC NHA TRANG").Bold().FontSize(10.5f).FontColor("#0B3D91");
                        });
                        row.RelativeItem().AlignRight().Column(c =>
                        {
                            c.Item().Text("CỘNG HÒA XÃ HỘI CHỦ NGHĨA VIỆT NAM").Bold().FontSize(9.5f);
                            c.Item().Text("Độc lập - Tự do - Hạnh phúc").Italic().FontSize(9);
                        });
                    });
                    col.Item().PaddingTop(10).AlignCenter()
                        .Text($"BÁO CÁO GIẢI TRÌNH TÌNH HÌNH QUẢN LÝ, SỬ DỤNG TÀI SẢN CÔNG {periodTitle}")
                        .Bold().FontSize(12.5f).FontColor("#0B3D91");
                    col.Item().AlignCenter()
                        .Text($"(Kính gửi: Đảng ủy Trường, Hội đồng Trường & Ban Giám hiệu — Theo QĐ 686/QĐ-ĐHNT ngày 11/05/2026)")
                        .Italic().FontSize(8.5f);
                    col.Item().PaddingBottom(8).LineHorizontal(1).LineColor("#0B3D91");
                });

                page.Content().Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Text("I. TỔNG QUAN TÀI SẢN CÔNG TOÀN TRƯỜNG").Bold().FontSize(10.5f).FontColor("#0B3D91");
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn();
                            c.RelativeColumn();
                            c.RelativeColumn();
                        });
                        void AddMetric(string label, string val)
                        {
                            t.Cell().Border(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).Column(mc =>
                            {
                                mc.Item().Text(label).FontSize(8).FontColor(Colors.Grey.Darken2);
                                mc.Item().Text(val).Bold().FontSize(10.5f).FontColor("#0B3D91");
                            });
                        }
                        AddMetric("Tổng số tài sản quản lý", $"{overview.TotalAssets} TS ({overview.InUseAssets} đang dùng / {overview.InStockAssets} trong kho)");
                        AddMetric("Tổng Nguyên giá", $"{overview.TotalOriginalCost:N0} ₫");
                        AddMetric("Giá trị còn lại / Hao mòn", $"{overview.TotalRemainingValue:N0} ₫ (HM: {overview.TotalAccumulatedDepreciation:N0} ₫)");
                        AddMetric("Đơn vị / Địa điểm NTU", $"{overview.TotalUnits} đơn vị ({overview.IndependentUnits} HTĐL) · {overview.TotalLocations} khu/phòng");
                        AddMetric("Chi phí bảo trì lũy kế", $"{overview.TotalMaintenanceCost:N0} ₫");
                        AddMetric("Doanh thu thuần khai thác", $"{overview.TotalExploitationNetRevenue:N0} ₫");
                    });

                    col.Item().Text($"II. BIẾN ĐỘNG TÀI SẢN CÔNG HẰNG QUÝ NĂM {overview.Year} (ĐIỀU 13.5)").Bold().FontSize(10.5f).FontColor("#0B3D91");
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(65);
                            c.ConstantColumn(55);
                            c.RelativeColumn();
                            c.ConstantColumn(55);
                            c.ConstantColumn(55);
                            c.RelativeColumn();
                        });
                        table.Header(h =>
                        {
                            foreach (var hText in new[] { "Quý", "Tăng (SL)", "Giá trị tăng (VNĐ)", "Đ.Chuyển", "Thanh lý", "DT thuần KT (VNĐ)" })
                                h.Cell().Background("#0B3D91").Padding(4).Text(hText).FontColor(Colors.White).Bold().FontSize(8.5f);
                        });
                        foreach (var q in overview.QuarterlyVariations)
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(q.QuarterLabel).Bold();
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(q.NewAssetsCount.ToString());
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text($"{q.NewAssetsValue:N0}");
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(q.TransfersCompletedCount.ToString());
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(q.DisposalsCompletedCount.ToString());
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text($"{q.ExploitationNetRevenue:N0}");
                        }
                    });

                    col.Item().Text("III. PHÂN BỔ TÀI SẢN THEO ĐƠN VỊ QUẢN LÝ").Bold().FontSize(10.5f).FontColor("#0B3D91");
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.ConstantColumn(75);
                            c.RelativeColumn(2);
                            c.ConstantColumn(45);
                            c.RelativeColumn();
                            c.RelativeColumn();
                        });
                        table.Header(h =>
                        {
                            foreach (var hText in new[] { "Mã ĐV", "Tên đơn vị", "SL", "Nguyên giá (VNĐ)", "Còn lại (VNĐ)" })
                                h.Cell().Background("#0B3D91").Padding(4).Text(hText).FontColor(Colors.White).Bold().FontSize(8.5f);
                        });
                        foreach (var u in overview.ByUnit)
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(u.Key).Bold();
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(u.Label);
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text(u.Count.ToString());
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text($"{u.OriginalCost:N0}");
                            table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(4).AlignRight().Text($"{u.RemainingValue:N0}");
                        }
                    });

                    col.Item().Text($"IV. CẢNH BÁO RỦI RO & KIẾN NGHỊ ĐIỀU HÀNH ({alerts.TotalAlerts} CẢNH BÁO)").Bold().FontSize(10.5f).FontColor("#0B3D91");
                    col.Item().Text($"• Nhàn rỗi/lãng phí (ALERT-01): {alerts.Alert01IdleCount}  |  • Sửa chữa không hiệu quả (ALERT-02): {alerts.Alert02IneffectiveRepairCount}  |  • Đến hạn bảo dưỡng/PCCC (ALERT-03): {alerts.Alert03MaintenanceDueCount}  |  • Sắp hết hạn HĐ/BH/VTH/PM (ALERT-04): {alerts.Alert04ExpiringCount}").FontSize(8.5f);

                    foreach (var a in alerts.Alerts.Take(10))
                    {
                        col.Item().PaddingLeft(8).Text($"[{a.AlertCode}] {a.EntityCode} — {a.Title}: {a.Description} ➔ Kiến nghị: {a.RecommendedAction}").FontSize(8.5f);
                    }

                    col.Item().PaddingTop(14).Row(r =>
                    {
                        r.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().Text("TRƯỞNG PHÒNG HẠ TẦNG & CNTT").Bold().FontSize(9);
                            c.Item().Text("(Ký, ghi rõ họ tên)").Italic().FontSize(8);
                        });
                        r.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().Text("TRƯỞNG PHÒNG TÀI CHÍNH").Bold().FontSize(9);
                            c.Item().Text("(Ký, ghi rõ họ tên)").Italic().FontSize(8);
                        });
                        r.RelativeItem().AlignCenter().Column(c =>
                        {
                            c.Item().Text("HIỆU TRƯỞNG").Bold().FontSize(9);
                            c.Item().Text("(Ký tên, đóng dấu)").Italic().FontSize(8);
                        });
                    });
                });

                page.Footer().AlignRight().Text($"Xuất tự động từ Hệ thống QLTS Công NTU · Ngày {NowVietnam():dd/MM/yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Darken1);
            });
        }).GeneratePdf();
    }

    public byte[] ExportAssetSummaryExcel(string scopeTitle, List<AssetBatchSummaryDto> batches)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("ThongKe_LoTaiSan");
        ws.Cell(1, 1).Value = "TRƯỜNG ĐẠI HỌC NHA TRANG — BÁO CÁO THỐNG KÊ TÀI SẢN THEO LÔ (TÀI SẢN ĐƠN VỊ)";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 13;
        ws.Cell(2, 1).Value = SafeExcelText($"Phạm vi: {scopeTitle} · Ngày xuất: {NowVietnam():dd/MM/yyyy HH:mm}");

        var headers = new[] { "STT", "Mã lô thiết bị", "Tên thiết bị", "Loại thiết bị", "Phiếu nhập", "Đơn vị", "Năm mua", "Số lượng", "Đơn giá (VNĐ)", "Thành tiền (VNĐ)" };
        for (var i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(4, i + 1);
            c.Value = headers[i];
            c.Style.Font.Bold = true;
            c.Style.Font.FontColor = XLColor.White;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
            c.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        var row = 5;
        for (var idx = 0; idx < batches.Count; idx++)
        {
            var b = batches[idx];
            ws.Cell(row, 1).Value = idx + 1;
            ws.Cell(row, 2).Value = SafeExcelText(b.BatchCode);
            ws.Cell(row, 3).Value = SafeExcelText(b.Name);
            ws.Cell(row, 4).Value = SafeExcelText(b.CategoryName);
            ws.Cell(row, 5).Value = SafeExcelText(b.ReceiptVoucherNo ?? "—");
            ws.Cell(row, 6).Value = SafeExcelText(b.ManagingUnitName);
            ws.Cell(row, 7).Value = b.PurchaseYear?.ToString() ?? "—";
            ws.Cell(row, 8).Value = $"{b.QuantityInUnit}/{b.TotalQuantityInBatch}";
            ws.Cell(row, 9).Value = b.UnitPrice;
            ws.Cell(row, 9).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 10).Value = b.TotalValue;
            ws.Cell(row, 10).Style.NumberFormat.Format = "#,##0";
            row++;
        }

        ws.Cell(row, 1).Value = "TỔNG CỘNG";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 8).Value = batches.Sum(b => b.QuantityInUnit);
        ws.Cell(row, 8).Style.Font.Bold = true;
        ws.Cell(row, 10).Value = batches.Sum(b => b.TotalValue);
        ws.Cell(row, 10).Style.Font.Bold = true;
        ws.Cell(row, 10).Style.NumberFormat.Format = "#,##0";

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportAssetListExcel(string scopeTitle, List<AssetDto> assets)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("TaiSan_TheoMa");
        ws.Cell(1, 1).Value = "TRƯỜNG ĐẠI HỌC NHA TRANG — DANH SÁCH TÀI SẢN THEO MÃ (PHIÊN BẢN)";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 13;
        ws.Cell(2, 1).Value = SafeExcelText($"Phạm vi: {scopeTitle} · Tổng số: {assets.Count} phiên bản · Ngày xuất: {NowVietnam():dd/MM/yyyy HH:mm}");

        var headers = new[] { "STT", "Mã tài sản", "Mã lô", "Tên thiết bị", "Loại thiết bị", "Phiếu nhập", "Năm mua", "Đơn vị", "Bộ phận SD / Phòng", "Người sử dụng", "Nguyên giá (VNĐ)", "Giá trị còn lại (VNĐ)", "Trạng thái" };
        for (var i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(4, i + 1);
            c.Value = headers[i];
            c.Style.Font.Bold = true;
            c.Style.Font.FontColor = XLColor.White;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
            c.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        var row = 5;
        for (var idx = 0; idx < assets.Count; idx++)
        {
            var a = assets[idx];
            ws.Cell(row, 1).Value = idx + 1;
            ws.Cell(row, 2).Value = SafeExcelText(a.AssetCode);
            ws.Cell(row, 3).Value = SafeExcelText(a.BatchCode ?? a.AssetCode);
            ws.Cell(row, 4).Value = SafeExcelText(a.Name);
            ws.Cell(row, 5).Value = SafeExcelText(a.CategoryName);
            ws.Cell(row, 6).Value = SafeExcelText(a.ReceiptVoucherNo ?? "—");
            ws.Cell(row, 7).Value = a.PurchaseYear?.ToString() ?? "—";
            ws.Cell(row, 8).Value = SafeExcelText(a.ManagingUnitName);
            ws.Cell(row, 9).Value = SafeExcelText(a.CurrentLocationName ?? "Chưa gắn phòng");
            ws.Cell(row, 10).Value = SafeExcelText(a.AssignedUserName ?? "—");
            ws.Cell(row, 11).Value = a.OriginalCost;
            ws.Cell(row, 11).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 12).Value = a.RemainingValue;
            ws.Cell(row, 12).Style.NumberFormat.Format = "#,##0";
            ws.Cell(row, 13).Value = ViValue(a.Status.ToString());
            row++;
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportAuditSessionExcel(
        string sessionCode, string title, string scopeUnitName, DateTimeOffset cutoff,
        int total, int matched, int wrongLoc, int broken, int missing, int surplus, int pending,
        List<(string Code, string Name, string ExpectedLoc, string ActualLoc, string Result, string AdjustmentStatus, string Note)> items)
    {
        using var wb = new XLWorkbook();

        // Sheet 1: Tổng hợp gửi Phòng KHTC
        var wsSum = wb.Worksheets.Add("TongHop_KiemKe");
        wsSum.Cell(1, 1).Value = "TRƯỜNG ĐẠI HỌC NHA TRANG — BÁO CÁO KẾT QUẢ KIỂM KÊ TÀI SẢN (GỬI PHÒNG KHTC)";
        wsSum.Cell(1, 1).Style.Font.Bold = true;
        wsSum.Cell(1, 1).Style.Font.FontSize = 13;
        wsSum.Cell(2, 1).Value = SafeExcelText($"Đợt kiểm kê: {title} ({sessionCode})");
        wsSum.Cell(3, 1).Value = $"Phạm vi: {scopeUnitName} · Mốc chốt: {ToVietnamTime(cutoff):dd/MM/yyyy HH:mm} · Ngày xuất: {NowVietnam():dd/MM/yyyy HH:mm}";

        var sumRows = new (string Label, int Value)[]
        {
            ("Tổng số tài sản theo sổ", total),
            ("Khớp sổ (Có)", matched),
            ("Sai vị trí", wrongLoc),
            ("Hư hỏng", broken),
            ("Thiếu so với sổ", missing),
            ("Thừa ngoài sổ", surplus),
            ("Chưa kiểm", pending),
        };
        wsSum.Cell(5, 1).Value = "Chỉ tiêu";
        wsSum.Cell(5, 2).Value = "Số lượng";
        for (var c = 1; c <= 2; c++)
        {
            var hc = wsSum.Cell(5, c);
            hc.Style.Font.Bold = true;
            hc.Style.Font.FontColor = XLColor.White;
            hc.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
        }
        for (var i = 0; i < sumRows.Length; i++)
        {
            wsSum.Cell(6 + i, 1).Value = sumRows[i].Label;
            wsSum.Cell(6 + i, 2).Value = sumRows[i].Value;
        }
        wsSum.Columns().AdjustToContents();

        // Sheet 2: Chi tiết phiên bản tài sản kiểm kê
        var ws = wb.Worksheets.Add("ChiTiet_KiemKe");
        ws.Cell(1, 1).Value = SafeExcelText($"CHI TIẾT KIỂM KÊ TÀI SẢN — {sessionCode}");
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 13;
        ws.Cell(2, 1).Value = $"{title} · Phạm vi: {scopeUnitName}";

        var headers = new[] { "STT", "Mã tài sản", "Tên tài sản", "Vị trí sổ sách", "Vị trí thực tế", "Kết quả kiểm kê", "Xử lý chênh lệch (BR-13)", "Ghi chú kiểm kê" };
        for (var i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(4, i + 1);
            c.Value = headers[i];
            c.Style.Font.Bold = true;
            c.Style.Font.FontColor = XLColor.White;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
            c.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        var row = 5;
        for (var idx = 0; idx < items.Count; idx++)
        {
            var it = items[idx];
            ws.Cell(row, 1).Value = idx + 1;
            ws.Cell(row, 2).Value = SafeExcelText(it.Code);
            ws.Cell(row, 3).Value = SafeExcelText(it.Name);
            ws.Cell(row, 4).Value = SafeExcelText(it.ExpectedLoc);
            ws.Cell(row, 5).Value = SafeExcelText(it.ActualLoc);
            ws.Cell(row, 6).Value = SafeExcelText(ViValue(it.Result));
            ws.Cell(row, 7).Value = SafeExcelText(ViValue(it.AdjustmentStatus));
            ws.Cell(row, 8).Value = SafeExcelText(it.Note);
            row++;
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
