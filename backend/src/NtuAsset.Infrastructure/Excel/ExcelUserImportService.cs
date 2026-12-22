using ClosedXML.Excel;
using NtuAsset.Application.Interfaces;

namespace NtuAsset.Infrastructure.Excel;

public class ExcelUserImportService : IExcelUserImportService
{
    public Task<List<ImportedUserRow>> ParseUsersExcelAsync(Stream stream, CancellationToken ct = default)
    {
        var result = new List<ImportedUserRow>();
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;

        for (var r = 2; r <= lastRow; r++)
        {
            var code = ws.Cell(r, 1).GetString().Trim();
            var fullName = ws.Cell(r, 2).GetString().Trim();
            var email = ws.Cell(r, 3).GetString().Trim();
            var unitCode = ws.Cell(r, 4).GetString().Trim();
            var roleCode = ws.Cell(r, 5).GetString().Trim();
            var pwd = ws.Cell(r, 6).GetString().Trim();

            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(fullName) && string.IsNullOrWhiteSpace(email))
                continue;

            DateTimeOffset? validFrom = TryParseDateOffset(ws.Cell(r, 7));
            DateTimeOffset? validTo = TryParseDateOffset(ws.Cell(r, 8));

            result.Add(new ImportedUserRow(
                r, code, fullName, email, unitCode, roleCode,
                string.IsNullOrWhiteSpace(pwd) ? null : pwd,
                validFrom, validTo));
        }

        return Task.FromResult(result);
    }

    public byte[] GenerateImportTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("DanhSachTaiKhoan");

        var headers = new[]
        {
            "MaCanBo (MCB/MGV)", "HoVaTen", "EmailNTU", "MaDonVi",
            "VaiTro (RoleCode)", "MatKhauBanDau (TuyChon)", "HieuLucTu (YYYY-MM-DD)", "HieuLucDen (YYYY-MM-DD)"
        };

        for (var i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3D91");
            cell.Style.Font.FontColor = XLColor.White;
        }

        // Sample rows
        ws.Cell(2, 1).Value = "GV101";
        ws.Cell(2, 2).Value = "Nguyễn Văn Minh";
        ws.Cell(2, 3).Value = "minh.nv@ntu.edu.vn";
        ws.Cell(2, 4).Value = "K_CNTT";
        ws.Cell(2, 5).Value = "STAFF";
        ws.Cell(2, 6).Value = "";

        ws.Cell(3, 1).Value = "TT2026";
        ws.Cell(3, 2).Value = "Trần Thị Thanh Trà";
        ws.Cell(3, 3).Value = "tra.ttt@ntu.edu.vn";
        ws.Cell(3, 4).Value = "P_TC";
        ws.Cell(3, 5).Value = "AUDITOR";
        ws.Cell(3, 6).Value = "";
        ws.Cell(3, 7).Value = "2026-12-01";
        ws.Cell(3, 8).Value = "2027-01-31";

        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static DateTimeOffset? TryParseDateOffset(IXLCell cell)
    {
        if (cell.IsEmpty()) return null;
        if (cell.DataType == XLDataType.DateTime)
            return new DateTimeOffset(DateTime.SpecifyKind(cell.GetDateTime(), DateTimeKind.Utc));

        var raw = cell.GetString().Trim();
        return DateTimeOffset.TryParse(raw, out var dt) ? dt.ToUniversalTime() : null;
    }
}
