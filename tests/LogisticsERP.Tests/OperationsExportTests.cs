using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using LogisticsERP.Api.Reporting;
using LogisticsERP.Application.OperationsReporting;
using Xunit;

namespace LogisticsERP.Tests;

public sealed class OperationsExportTests
{
    internal static readonly XNamespace SheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    internal static XDocument Part(byte[] bytes, string name)
    {
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        using var stream = zip.GetEntry(name)!.Open();
        return XDocument.Load(stream);
    }
    internal static XElement? Cell(XDocument document, string address) =>
        document.Descendants(SheetNs + "c").SingleOrDefault(x => (string?)x.Attribute("r") == address);
    internal static string Text(XElement? cell) => cell?.Descendants(SheetNs + "t").SingleOrDefault()?.Value ?? "";
    static JsonElement Shipment(string tracking, string id = "9223372036854775807") =>
        JsonSerializer.SerializeToElement(new { totalCount = 1, generatedAtUtc = "2026-10-11T12:34:56.1234567", from = "2026-10-01", to = "2026-10-11",
            items = new[] { new { id, trackingNo = tracking, status = "SORTED", createdAtUtc = "2026-10-01T10:20:30", receivedAtUtc = (string?)null } } });

    [Fact]
    public void Workbook_Preserves_Identifiers_And_Untrusted_Text_Without_Formulas()
    {
        var tracking = "=HYPERLINK(\"https://invalid.example\",\"اختبار & < >\")";
        var bytes = OperationsWorkbook.Create("shipments", Shipment(tracking), new(), 123);
        var sheet = Part(bytes, "xl/worksheets/sheet1.xml");
        Assert.Equal("9223372036854775807", Text(Cell(sheet, "A8")));
        Assert.Equal("inlineStr", (string?)Cell(sheet, "A8")?.Attribute("t"));
        Assert.Equal(tracking, Text(Cell(sheet, "B8")));
        Assert.Empty(sheet.Descendants(SheetNs + "f"));
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.DoesNotContain(zip.Entries, x => x.FullName.Contains("external", StringComparison.OrdinalIgnoreCase) || x.FullName.EndsWith(".bin"));
        foreach (var name in new[] { "_rels/.rels", "xl/_rels/workbook.xml.rels" })
            Assert.DoesNotContain(Part(bytes, name).Descendants(), x => (string?)x.Attribute("TargetMode") == "External");
    }

    [Fact]
    public void Workbook_Uses_Typed_Dates_And_Preserves_Blanks_And_RTL_Layout()
    {
        var bytes = OperationsWorkbook.Create("shipments", Shipment("000123456789012345678901"), new(), 1);
        var sheet = Part(bytes, "xl/worksheets/sheet1.xml");
        Assert.Equal("000123456789012345678901", Text(Cell(sheet, "B8")));
        Assert.Null(Cell(sheet, "K8"));
        var serial = double.Parse(Cell(sheet, "J8")!.Element(SheetNs + "v")!.Value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(new DateTime(2026, 10, 1, 10, 20, 30), DateTime.FromOADate(serial));
        Assert.Equal("1", (string?)sheet.Descendants(SheetNs + "sheetView").Single().Attribute("rightToLeft"));
        Assert.Equal("0", (string?)sheet.Descendants(SheetNs + "sheetView").Single().Attribute("showGridLines"));
        Assert.Equal("7", (string?)sheet.Descendants(SheetNs + "pane").Single().Attribute("ySplit"));
        Assert.Equal("2", (string?)sheet.Descendants(SheetNs + "pane").Single().Attribute("xSplit"));
        Assert.Equal("A7:M8", (string?)sheet.Descendants(SheetNs + "autoFilter").Single().Attribute("ref"));
    }

    [Fact]
    public void Workbook_Rejects_Partial_Or_Oversized_Report_Data()
    {
        var partial = JsonSerializer.SerializeToElement(new { totalCount = 2, items = Array.Empty<object>() });
        Assert.Throws<InvalidOperationException>(() => OperationsWorkbook.Create("shipments", partial, new(), 1));
        var oversized = JsonSerializer.SerializeToElement(new { totalCount = 10001, items = Array.Empty<object>() });
        Assert.Throws<InvalidOperationException>(() => OperationsWorkbook.Create("shipments", oversized, new(), 1));
    }

    [Fact]
    public void Workbook_Package_Parts_Use_Valid_Spreadsheet_Namespaces_And_Relationships()
    {
        var bytes = OperationsWorkbook.Create("shipments", Shipment("ABC"), new(), 1);
        using var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read);
        Assert.Equal(7, zip.Entries.Count);
        foreach (var name in new[] { "xl/workbook.xml", "xl/styles.xml", "xl/worksheets/sheet1.xml", "xl/worksheets/sheet2.xml" })
            Assert.All(Part(bytes, name).Descendants(), x => Assert.Equal(SheetNs, x.Name.Namespace));
        var workbook = Part(bytes, "xl/workbook.xml");
        Assert.Equal(new[] { "الشحنات", "الفلاتر" }, workbook.Descendants(SheetNs + "sheet").Select(x => (string)x.Attribute("name")!));
    }

    [Fact]
    public void Workbook_Removes_Illegal_Xml_Controls_And_Preserves_Unicode()
    {
        var bytes = OperationsWorkbook.Create("shipments", Shipment("عربي\u0001📦"), new(), 1);
        Assert.Equal("عربي📦", Text(Cell(Part(bytes, "xl/worksheets/sheet1.xml"), "B8")));
    }

    [Fact]
    public void Workbook_Summary_Preserves_Numeric_Zero_And_Unknown_Status_Codes()
    {
        var data = JsonSerializer.SerializeToElement(new { generatedAtUtc = "2026-10-11", shipmentsCreated = 0, currentCustodyCount = 0,
            deliveryAttemptCount = 0, attemptedShipmentCount = 0, returnRequestCount = 0,
            shipmentsByCurrentStatus = new[] { new { status = "FUTURE_STATUS", count = 0 } },
            currentCustodyByType = Array.Empty<object>(), deliveryAttemptsByResult = Array.Empty<object>(), returnsByKindAndStatus = Array.Empty<object>() });
        var sheet = Part(OperationsWorkbook.Create("summary", data, new(), 1), "xl/worksheets/sheet1.xml");
        Assert.Equal("0", Cell(sheet, "D8")!.Element(SheetNs + "v")!.Value);
        Assert.Equal("FUTURE_STATUS", Text(Cell(sheet, "B13")));
        Assert.Equal("FUTURE_STATUS", Text(Cell(sheet, "C13")));
    }
}
