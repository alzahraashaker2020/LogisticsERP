using ClosedXML.Excel;
using LogisticsERP.Application.Core;

namespace LogisticsERP.Data.Workbooks;

public sealed class GeographyWorkbookWriter : IGeographyWorkbookWriter
{
    public byte[] Write(bool areas, IReadOnlyList<GeographyExportRow> rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(areas ? "المناطق" : "المحافظات");
        sheet.RightToLeft = true;
        string[] headers = areas
            ? ["المعرف", "الكود", "الاسم بالإنجليزية", "الاسم بالعربية", "نشط", "معرف المحافظة"]
            : ["المعرف", "الكود", "الاسم بالإنجليزية", "الاسم بالعربية", "نشط"];
        for (var col = 0; col < headers.Length; col++) sheet.Cell(1, col + 1).Value = headers[col];
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index]; var n = index + 2;
            sheet.Cell(n, 1).Value = row.Id;
            sheet.Cell(n, 2).Style.NumberFormat.Format = "@";
            sheet.Cell(n, 2).Value = row.Code;
            sheet.Cell(n, 3).Value = row.NameEn;
            sheet.Cell(n, 4).Value = row.NameAr ?? "";
            sheet.Cell(n, 5).Value = row.IsActive ? "نعم" : "لا";
            if (areas && row.GovernorateId.HasValue) sheet.Cell(n, 6).Value = row.GovernorateId.Value;
        }
        sheet.Range(1, 1, Math.Max(1, rows.Count + 1), headers.Length).SetAutoFilter();
        var header = sheet.Range(1, 1, 1, headers.Length);
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#142B45");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.Column(1).Width = 14; sheet.Column(2).Width = 22;
        sheet.Columns(3, 4).Width = 36; sheet.Column(5).Width = 12;
        if (areas) sheet.Column(6).Width = 20;
        sheet.Protect().AllowedElements = XLSheetProtectionElements.SelectEverything | XLSheetProtectionElements.AutoFilter;
        var instructions = workbook.AddWorksheet("تعليمات");
        instructions.RightToLeft = true;
        instructions.Cell("A1").Value = "بيانات مشتركة للعرض والتنزيل فقط";
        instructions.Cell("A2").Value = "هذا الملف للتصفح. لا يسمح النظام برفعه لتعديل المحافظات أو المناطق.";
        instructions.Cell("A3").Value = "التنزيل يشمل جميع الصفوف المطابقة للفلاتر، وليس الصفحة الظاهرة فقط.";
        instructions.Column(1).Width = 100;
        instructions.Range("A1:A3").Style.Alignment.WrapText = true;
        instructions.Row(2).Height = 36;
        using var stream = new MemoryStream(); workbook.SaveAs(stream); return stream.ToArray();
    }
}
