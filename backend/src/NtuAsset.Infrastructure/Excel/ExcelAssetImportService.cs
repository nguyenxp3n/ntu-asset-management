using ClosedXML.Excel;
using NtuAsset.Application.Interfaces;

namespace NtuAsset.Infrastructure.Excel;

/// <summary>
/// WF-10 (Điều 7.3 QĐ 686): Nhập hàng loạt tài sản từ phần mềm quản lý hiện hành của Trường ĐH Nha Trang.
/// </summary>
public class ExcelAssetImportService : IExcelAssetImportService
{
    public Task<List<ImportedAssetRow>> ParseAssetsExcelAsync(Stream stream, CancellationToken ct = default)
    {
        var result = new List<ImportedAssetRow>();
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

        for (var r = 2; r <= lastRow; r++)
        {
            var code = ws.Cell(r, 1).GetString().Trim();
            var name = ws.Cell(r, 2).GetString().Trim();
            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(name))
                continue;

            var modelCode = ws.Cell(r, 3).GetString().Trim();
            var unitCode = ws.Cell(r, 4).GetString().Trim();
            var locCode = ws.Cell(r, 5).GetString().Trim();
            var funding = ws.Cell(r, 6).GetString().Trim();
            var purpose = ws.Cell(r, 7).GetString().Trim();

            decimal? cost = null;
            if (!ws.Cell(r, 8).IsEmpty())
            {
                if (ws.Cell(r, 8).DataType == XLDataType.Number)
                    cost = (decimal)ws.Cell(r, 8).GetDouble();
                else if (decimal.TryParse(ws.Cell(r, 8).GetString().Trim(), out var parsed))
                    cost = parsed;
            }

            DateOnly? putInUse = null;
            if (!ws.Cell(r, 9).IsEmpty())
            {
                if (ws.Cell(r, 9).DataType == XLDataType.DateTime)
                    putInUse = DateOnly.FromDateTime(ws.Cell(r, 9).GetDateTime());
                else if (DateOnly.TryParse(ws.Cell(r, 9).GetString().Trim(), out var d))
                    putInUse = d;
            }

            var secretRaw = ws.Cell(r, 10).GetString().Trim().ToLowerInvariant();
            var isSecret = secretRaw is "true" or "1" or "co" or "có" or "yes";
            var specs = ws.Cell(r, 11).GetString().Trim();

            result.Add(new ImportedAssetRow(
                r, code, name, modelCode, unitCode,
                string.IsNullOrWhiteSpace(locCode) ? null : locCode,
                string.IsNullOrWhiteSpace(funding) ? "INVESTMENT_PURCHASE" : funding,
                string.IsNullOrWhiteSpace(purpose) ? "DIRECT_MISSION" : purpose,
                cost, putInUse, isSecret,
                string.IsNullOrWhiteSpace(specs) ? null : specs));
        }

        return Task.FromResult(result);
    }

    public byte[] GenerateAssetImportTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("DongBoTaiSanNTU");

        var headers = new[]
        {
            "MaTaiSan", "TenTaiSan", "MaModel", "MaDonVi", "MaPhong (TuyChon)",
            "NguonHinhThanh", "MucDichSuDung", "NguyenGiaVND (DeTrong=ChoDinhGia)",
            "NgayDuaVaoSD (YYYY-MM-DD)", "BiMatNhaNuoc (TRUE/FALSE)", "ThongSoJSON"
        };

        for (var i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = headers[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
            c.Style.Font.FontColor = XLColor.White;
        }

        ws.Cell(2, 1).Value = "NTU-IMP-001";
        ws.Cell(2, 2).Value = "Máy trạm Workstation AI đồng bộ từ sổ cũ";
        ws.Cell(2, 3).Value = "MOD_PC_DELL";
        ws.Cell(2, 4).Value = "K_CNTT";
        ws.Cell(2, 5).Value = "G8_301";
        ws.Cell(2, 6).Value = "SCIENCE_TECH_PROJECT";
        ws.Cell(2, 7).Value = "DIRECT_MISSION";
        ws.Cell(2, 8).Value = 45000000;
        ws.Cell(2, 9).Value = "2025-09-01";
        ws.Cell(2, 10).Value = "FALSE";
        ws.Cell(2, 11).Value = """{"cpu":"Intel Xeon","ram":"64GB","gpu":"RTX 4090"}""";

        ws.Cell(3, 1).Value = "NTU-IMP-002";
        ws.Cell(3, 2).Value = "Kính hiển vi cũ chưa hạch toán nguyên giá";
        ws.Cell(3, 3).Value = "MOD_LAB_SCOPE";
        ws.Cell(3, 4).Value = "TT_NCPTCNC";
        ws.Cell(3, 5).Value = "LAB_CNC01";
        ws.Cell(3, 6).Value = "SPONSORSHIP_DONATION_JV";
        ws.Cell(3, 7).Value = "DIRECT_MISSION";
        ws.Cell(3, 8).Value = ""; // Để trống -> tự gắn cờ IsPendingAccountingValuation (Điều 33.1.c)
        ws.Cell(3, 9).Value = "2022-03-15";
        ws.Cell(3, 10).Value = "FALSE";
        ws.Cell(3, 11).Value = """{"magnification":"1000x"}""";

        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
