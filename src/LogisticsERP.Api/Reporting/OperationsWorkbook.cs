using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Xml;
using LogisticsERP.Application.OperationsReporting;

namespace LogisticsERP.Api.Reporting;

/// <summary>Writes static report snapshots as standard, macro-free Open XML workbooks.</summary>
public static class OperationsWorkbook
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    const string Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    const string Relationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    enum Kind { Text, Number, Date }
    sealed record Cell(string? Value, Kind Type = Kind.Text);
    sealed record Column(string Key, string Label, double Width = 22, Kind Type = Kind.Text, bool Translate = false);

    static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CREATED"] = "بانتظار الاستلام", ["MISSING_FROM_MERCHANT"] = "لم تُستلم من التاجر",
        ["RECEIVED_FROM_MERCHANT"] = "تم الاستلام من التاجر", ["SORTED"] = "تم الفرز",
        ["ASSIGNED_TO_COURIER"] = "مسندة لمندوب", ["ASSIGNED_TO_AGENT"] = "مسندة لوكيل",
        ["RECEIVED_BY_COURIER"] = "استلمها المندوب", ["RECEIVED_BY_AGENT"] = "استلمها الوكيل",
        ["OUT_FOR_DELIVERY"] = "خرجت للتسليم", ["DELIVERED"] = "تم التسليم",
        ["CUSTOMER_REFUSED"] = "رفض العميل", ["CUSTOMER_NOT_AVAILABLE"] = "العميل غير متاح",
        ["WRONG_ADDRESS"] = "عنوان غير صحيح", ["PHONE_CLOSED_NO_RESPONSE"] = "الهاتف مغلق أو لا يرد",
        ["RESCHEDULE"] = "إعادة تحديد الموعد", ["OTHER"] = "سبب آخر",
        ["RETURN_REQUESTED"] = "طلب إرجاع", ["RETURN_APPROVED"] = "اعتماد الإرجاع",
        ["RETURN_IN_PROGRESS"] = "الإرجاع قيد التنفيذ", ["RETURNED_TO_WAREHOUSE"] = "أعيدت إلى المخزن",
        ["RETURNED_TO_MERCHANT"] = "أعيدت إلى التاجر", ["CANCELLED"] = "ملغاة",
        ["REQUESTED"] = "بانتظار المراجعة", ["APPROVED"] = "معتمد", ["REJECTED"] = "مرفوض",
        ["IN_PROGRESS"] = "قيد التنفيذ", ["COMPLETED"] = "مكتمل", ["CLOSED"] = "مغلق",
        ["PICKUP_ASSIGNED"] = "تم إسناد التقاط المرتجع", ["PICKED_UP"] = "تم التقاط المرتجع",
        ["AT_WAREHOUSE"] = "في المخزن", ["WAREHOUSE"] = "مخزن", ["COURIER"] = "مندوب",
        ["AGENT"] = "وكيل", ["MERCHANT"] = "تاجر", ["CUSTOMER"] = "عميل",
        ["RECEIPT"] = "انتظار الاستلام", ["RECEIPT_EXCEPTION"] = "استلام غير مكتمل", ["SORTING"] = "انتظار الفرز",
        ["ASSIGNMENT"] = "انتظار الإسناد", ["HANDOVER"] = "انتظار تسليم العهدة", ["DISPATCH"] = "انتظار الخروج",
        ["DELIVERY_ATTEMPT"] = "انتظار محاولة التسليم", ["RETURN_REVIEW"] = "انتظار مراجعة المرتجع",
        ["RETURN_START"] = "انتظار بدء الإرجاع", ["RETURN_TRANSPORT"] = "انتظار وصول المرتجع",
        ["MERCHANT_HANDOVER"] = "انتظار تسليم التاجر", ["FUTURE"] = "موعد قادم", ["DUE"] = "الموعد حلّ", ["UNSCHEDULED"] = "بدون موعد",
        ["true"] = "نعم", ["false"] = "لا", ["PRE_DELIVERY"] = "قبل التسليم", ["POST_DELIVERY"] = "بعد التسليم"
    };
    static string Label(string code) => Labels.GetValueOrDefault(code, code);
    static Cell Text(object? value) => new(Convert.ToString(value, Invariant));
    static Cell Number(long value) => new(value.ToString(Invariant), Kind.Number);
    static string Value(JsonElement row, string key) =>
        !row.TryGetProperty(key, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined
            ? "" : value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText();

    public static byte[] Create(string report, JsonElement data, OperationsReportQuery query, long company,
        CancellationToken ct = default)
    {
        var (title, description, columns) = Layout(report);
        var rows = report == "summary" ? Summary(data) : Records(data, columns);
        var count = report == "summary" ? rows.Count() : data.GetProperty("totalCount").GetInt64();
        if (report != "summary" && (count > 10000 || count != data.GetProperty("items").GetArrayLength()))
            throw new InvalidOperationException("Export must contain the complete filtered result.");
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Part(zip, "[Content_Types].xml", w =>
            {
                w.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
                Empty(w, "Default", ("Extension", "rels"), ("ContentType", "application/vnd.openxmlformats-package.relationships+xml"));
                Empty(w, "Default", ("Extension", "xml"), ("ContentType", "application/xml"));
                foreach (var (path, type) in new[] {
                    ("/xl/workbook.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"),
                    ("/xl/styles.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"),
                    ("/xl/worksheets/sheet1.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"),
                    ("/xl/worksheets/sheet2.xml", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml") })
                    Empty(w, "Override", ("PartName", path), ("ContentType", type));
                w.WriteEndElement();
            });
            Part(zip, "_rels/.rels", w => Relations(w, [("rId1", "officeDocument", "xl/workbook.xml")]));
            Part(zip, "xl/_rels/workbook.xml.rels", w => Relations(w,
                [("rId1", "worksheet", "worksheets/sheet1.xml"), ("rId2", "worksheet", "worksheets/sheet2.xml"), ("rId3", "styles", "styles.xml")]));
            Part(zip, "xl/workbook.xml", w =>
            {
                w.WriteStartElement("workbook", Spreadsheet);
                w.WriteAttributeString("xmlns", "r", null, Relationships);
                w.WriteStartElement("bookViews"); Empty(w, "workbookView", ("activeTab", "0")); w.WriteEndElement();
                w.WriteStartElement("sheets");
                foreach (var (name, id) in new[] { (title, 1), ("الفلاتر", 2) })
                {
                    w.WriteStartElement("sheet"); w.WriteAttributeString("name", name);
                    w.WriteAttributeString("sheetId", id.ToString(Invariant));
                    w.WriteAttributeString("r", "id", Relationships, "rId" + id); w.WriteEndElement();
                }
                w.WriteEndElement(); w.WriteEndElement();
            });
            Part(zip, "xl/styles.xml", Styles);
            Part(zip, "xl/worksheets/sheet1.xml", w => Sheet(w, title, description, columns,
                rows, count, Value(data, "generatedAtUtc"), true, ct));
            Part(zip, "xl/worksheets/sheet2.xml", w => Sheet(w, "الفلاتر", "التواريخ بتوقيت UTC. البيانات ثابتة وقت الاستخراج.",
                [new("", "الفلتر", 30), new("", "القيمة", 32)], Filters(report, data, query, company),
                null, Value(data, "generatedAtUtc"), false, ct));
        }
        return stream.ToArray();
    }

    static (string Title, string Description, Column[] Columns) Layout(string report) => report switch
    {
        "summary" => ("ملخص التشغيل", "الشحنات حسب الإنشاء، والأحداث حسب تاريخها. العهدة الحالية تشمل كل العهد المفتوحة.",
            [new("", "المؤشر", 35), new("", "الفئة", 35), new("", "الكود", 46), new("", "العدد", 18, Kind.Number)]),
        "shipments" => ("الشحنات", "الشحنات المنشأة خلال الفترة، بحالتها الحالية وقت الاستخراج.",
            [new("id", "رقم الشحنة"), new("trackingNo", "رقم التتبع", 30), new("branchId", "رقم الفرع"), new("merchantId", "رقم التاجر"),
            new("governorateId", "رقم المحافظة"), new("areaId", "رقم المنطقة"), new("status", "الحالة", 30, Translate: true), new("status", "كود الحالة", 30),
            new("location", "الموقع", Translate: true), new("createdAtUtc", "تاريخ الإنشاء UTC", 29, Kind.Date),
            new("receivedAtUtc", "تاريخ الاستلام UTC", 29, Kind.Date), new("holderType", "صاحب العهدة", Translate: true), new("holderId", "رقم صاحب العهدة")]),
        "custody" => ("العهدة الحالية", "العهد المفتوحة لدى المخزن والمندوب والوكيل. الفترة إن وجدت تخص بدء العهدة.",
            [new("id", "رقم العهدة"), new("trackingNo", "رقم التتبع", 30), new("shipmentId", "رقم الشحنة"), new("branchId", "رقم الفرع"),
            new("merchantId", "رقم التاجر"), new("shipmentStatus", "حالة الشحنة", 30, Translate: true), new("shipmentStatus", "كود الحالة", 30),
            new("holderType", "صاحب العهدة", Translate: true), new("holderId", "رقم صاحب العهدة"),
            new("fromAtUtc", "بدء العهدة UTC", 29, Kind.Date), new("heldSeconds", "مدة العهدة بالثواني", 25, Kind.Number)]),
        "delivery-attempts" => ("محاولات التوصيل", "كل صف محاولة مستقلة. المندوب أو الوكيل هو صاحب الإسناد وقت المحاولة.",
            [new("id", "رقم المحاولة"), new("trackingNo", "رقم التتبع", 30), new("shipmentId", "رقم الشحنة"), new("branchId", "رقم الفرع"),
            new("merchantId", "رقم التاجر"), new("attemptNo", "ترتيب المحاولة", 20, Kind.Number), new("resultCode", "النتيجة", 32, Translate: true),
            new("resultCode", "كود النتيجة", 32), new("attemptAtUtc", "تاريخ المحاولة UTC", 29, Kind.Date),
            new("holderType", "صاحب الإسناد", Translate: true), new("holderId", "رقم صاحب الإسناد"), new("scheduledAtUtc", "الموعد الجديد UTC", 29, Kind.Date)]),
        "returns" => ("المرتجعات", "الطلبات حسب تاريخ طلب الإرجاع، بحالتها الحالية. النوع والرقم يحددان الطلب.",
            [new("id", "رقم الطلب"), new("trackingNo", "رقم التتبع", 30), new("kind", "نوع المرتجع", Translate: true), new("kind", "كود النوع", 25),
            new("shipmentId", "رقم الشحنة"), new("branchId", "رقم الفرع"), new("merchantId", "رقم التاجر"), new("status", "حالة الطلب", 32, Translate: true),
            new("status", "كود الحالة", 30), new("reasonCode", "كود السبب", 30), new("requestedAtUtc", "تاريخ الطلب UTC", 29, Kind.Date),
            new("currentHolderType", "صاحب العهدة الحالي", 25, Translate: true), new("currentHolderId", "رقم صاحب العهدة")]),
        "waiting" => ("الشحنات المنتظرة", "المرحلة الحالية. مهلة التسليم 24 ساعة من الخروج؛ مواعيد إعادة التوصيل مستقلة. التوقيت UTC.",
            [new("id", "رقم الشحنة"), new("trackingNo", "رقم التتبع", 30), new("branchId", "رقم الفرع"), new("merchantId", "رقم التاجر"),
            new("stage", "المرحلة", 30, Translate: true), new("status", "حالة الشحنة", 30, Translate: true),
            new("holderType", "صاحب العهدة", Translate: true), new("holderId", "رقم صاحب العهدة"),
            new("waitingSinceUtc", "بدء الانتظار UTC", 29, Kind.Date), new("waitingSeconds", "الانتظار بالثواني", 25, Kind.Number),
            new("scheduledAtUtc", "موعد إعادة التوصيل UTC", 29, Kind.Date), new("scheduleState", "حالة الموعد", Translate: true),
            new("dueAtUtc", "حد الموعد UTC", 29, Kind.Date), new("isOverdue", "متأخرة", Translate: true),
            new("overdueSeconds", "التأخير بالثواني", 25, Kind.Number), new("waitingSinceSource", "مصدر بدء الانتظار", 30),
            new("stage", "كود المرحلة", 30), new("status", "كود الحالة", 30), new("deadlineReason", "قاعدة الموعد", 30)]),
        _ => throw new ArgumentException("Unknown operations report", nameof(report))
    };

    static IEnumerable<IReadOnlyList<Cell>> Records(JsonElement data, Column[] columns)
    {
        foreach (var row in data.GetProperty("items").EnumerateArray())
            yield return columns.Select(c => new Cell(c.Translate ? Label(Value(row, c.Key)) : Value(row, c.Key), c.Type)).ToArray();
    }

    static IEnumerable<IReadOnlyList<Cell>> Summary(JsonElement data)
    {
        foreach (var (key, label) in new[] { ("shipmentsCreated", "الشحنات المنشأة في الفترة"), ("currentCustodyCount", "العهد المفتوحة حاليًا"),
            ("deliveryAttemptCount", "محاولات التوصيل في الفترة"), ("attemptedShipmentCount", "الشحنات التي لها محاولة في الفترة"), ("returnRequestCount", "طلبات المرتجعات في الفترة") })
            yield return new[] { Text(label), Text(null), Text(null), Number(data.GetProperty(key).GetInt64()) };
        foreach (var (key, label, code) in new[] { ("shipmentsByCurrentStatus", "الشحنات حسب الحالة الحالية", "status"),
            ("currentCustodyByType", "العهدة الحالية حسب النوع", "holderType"), ("deliveryAttemptsByResult", "محاولات التوصيل حسب النتيجة", "resultCode"),
            ("returnsByKindAndStatus", "المرتجعات حسب النوع والحالة", "status") })
            foreach (var row in data.GetProperty(key).EnumerateArray())
            {
                var value = Value(row, code); var kind = Value(row, "kind");
                yield return new[] { Text(label), Text((kind == "" ? "" : Label(kind) + " / ") + Label(value)),
                    Text((kind == "" ? "" : kind + " / ") + value), Number(row.GetProperty("count").GetInt64()) };
            }
    }

    static IEnumerable<IReadOnlyList<Cell>> Filters(string report, JsonElement data, OperationsReportQuery query, long company)
    {
        yield return new[] { Text("الشركة"), Text(company) };
        yield return new[] { Text("التقرير"), Text(Layout(report).Title) };
        yield return new[] { Text("من"), new Cell(Value(data, "from"), Kind.Date) };
        yield return new[] { Text("إلى، شامل اليوم بالكامل"), new Cell(Value(data, "to"), Kind.Date) };
        foreach (var (label, value) in new (string, object?)[] { ("رقم الفرع", query.BranchId), ("رقم التاجر", query.MerchantId),
            ("رقم المحافظة", query.GovernorateId), ("رقم المنطقة", query.AreaId), ("كود الحالة", query.Status),
            ("نوع صاحب العهدة", query.HolderType), ("رقم صاحب العهدة", query.HolderId), ("نوع المرتجع", query.ReturnKind), ("مرحلة الانتظار", query.WaitingStage), ("أقل ساعات انتظار", query.MinWaitingHours), ("المتأخرة فقط", query.OverdueOnly) })
            yield return new[] { Text(label), Text(value ?? "الكل") };
        yield return new[] { Text("نطاق التصدير"), Text("كل النتائج المطابقة للفلاتر") };
        yield return new[] { Text("التوقيت"), Text("UTC") };
    }

    static void Sheet(XmlWriter w, string title, string description, Column[] columns, IEnumerable<IReadOnlyList<Cell>> rows,
        long? count, string generated, bool filter, CancellationToken ct)
    {
        w.WriteStartElement("worksheet", Spreadsheet);
        w.WriteStartElement("sheetViews"); w.WriteStartElement("sheetView");
        w.WriteAttributeString("workbookViewId", "0"); w.WriteAttributeString("rightToLeft", "1"); w.WriteAttributeString("showGridLines", "0");
        if (filter)
        {
            Empty(w, "pane", ("xSplit", "2"), ("ySplit", "7"), ("topLeftCell", "C8"), ("activePane", "bottomRight"), ("state", "frozen"));
            Empty(w, "selection", ("pane", "bottomRight"), ("activeCell", "C8"), ("sqref", "C8"));
        }
        else
        {
            Empty(w, "pane", ("ySplit", "7"), ("topLeftCell", "A8"), ("activePane", "bottomLeft"), ("state", "frozen"));
            Empty(w, "selection", ("pane", "bottomLeft"), ("activeCell", "A8"), ("sqref", "A8"));
        }
        w.WriteEndElement(); w.WriteEndElement();
        Empty(w, "sheetFormatPr", ("defaultRowHeight", "22"));
        w.WriteStartElement("cols");
        for (var i = 0; i < columns.Length; i++)
            Empty(w, "col", ("min", (i + 1).ToString(Invariant)), ("max", (i + 1).ToString(Invariant)), ("width", columns[i].Width.ToString(Invariant)), ("customWidth", "1"));
        w.WriteEndElement(); w.WriteStartElement("sheetData");
        Row(w, 2, [Text(title)], 4, 28);
        Row(w, 3, [Text(description)], 5, 24);
        Row(w, 4, [Text("تاريخ الاستخراج UTC"), new(generated, Kind.Date)], null);
        if (count.HasValue) Row(w, 5, [Text("عدد صفوف التقرير"), Number(count.Value)], null);
        Row(w, 7, columns.Select(c => Text(c.Label)).ToArray(), 1, 32);
        var index = 8;
        foreach (var row in rows) { ct.ThrowIfCancellationRequested(); Row(w, index++, row, null); }
        w.WriteEndElement();
        if (filter) Empty(w, "autoFilter", ("ref", $"A7:{ColumnName(columns.Length)}{Math.Max(7, index - 1)}"));
        Empty(w, "pageMargins", ("left", "0.3"), ("right", "0.3"), ("top", "0.5"), ("bottom", "0.5"), ("header", "0.3"), ("footer", "0.3"));
        w.WriteEndElement();
    }

    static void Row(XmlWriter w, int row, IReadOnlyList<Cell> cells, int? style, int height = 22)
    {
        w.WriteStartElement("row"); w.WriteAttributeString("r", row.ToString(Invariant));
        w.WriteAttributeString("ht", height.ToString(Invariant)); w.WriteAttributeString("customHeight", "1");
        for (var i = 0; i < cells.Count; i++)
        {
            var cell = cells[i]; if (string.IsNullOrEmpty(cell.Value)) continue;
            var value = cell.Value; var kind = cell.Type;
            if (kind == Kind.Date)
            {
                if (DateTime.TryParse(value, Invariant, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var date) && date.Year >= 1900)
                    value = date.ToOADate().ToString("R", Invariant);
                else kind = Kind.Text;
            }
            // Excel numbers retain only 15 significant digits. Identifiers are always text.
            if (kind == Kind.Number && value.TrimStart('-').Length > 15) kind = Kind.Text;
            var cellStyle = style ?? (kind == Kind.Date ? 3 : kind == Kind.Number ? 2 : 0);
            if (style is null && row >= 8 && row % 2 == 0) cellStyle = kind == Kind.Date ? 8 : kind == Kind.Number ? 7 : 6;
            w.WriteStartElement("c"); w.WriteAttributeString("r", ColumnName(i + 1) + row);
            w.WriteAttributeString("s", cellStyle.ToString(Invariant));
            if (kind == Kind.Text)
            {
                w.WriteAttributeString("t", "inlineStr"); w.WriteStartElement("is"); w.WriteStartElement("t");
                w.WriteAttributeString("xml", "space", "http://www.w3.org/XML/1998/namespace", "preserve");
                w.WriteString(Clean(value)); w.WriteEndElement(); w.WriteEndElement();
            }
            else w.WriteElementString("v", value);
            w.WriteEndElement();
        }
        w.WriteEndElement();
    }

    static string Clean(string value)
    {
        var text = new StringBuilder();
        foreach (var rune in value.EnumerateRunes())
            if (rune.Value is 9 or 10 or 13 or >= 32 and <= 0xD7FF or >= 0xE000 and <= 0xFFFD or >= 0x10000 and <= 0x10FFFF)
                text.Append(rune.ToString());
        if (text.Length > 32767) throw new InvalidOperationException("Report text exceeds the Excel cell limit.");
        return text.ToString();
    }
    static string ColumnName(int column)
    {
        var result = "";
        while (column > 0) { column--; result = (char)('A' + column % 26) + result; column /= 26; }
        return result;
    }
    static void Part(ZipArchive zip, string path, Action<XmlWriter> write)
    {
        using var output = zip.CreateEntry(path, CompressionLevel.Fastest).Open();
        using var w = XmlWriter.Create(output, new XmlWriterSettings { Encoding = new UTF8Encoding(false), CloseOutput = false });
        w.WriteStartDocument(); write(w); w.WriteEndDocument();
    }
    static void Empty(XmlWriter w, string element, params (string Name, string Value)[] attributes)
    {
        w.WriteStartElement(element);
        foreach (var (name, value) in attributes) w.WriteAttributeString(name, value);
        w.WriteEndElement();
    }
    static void Relations(XmlWriter w, (string Id, string Type, string Target)[] relations)
    {
        w.WriteStartElement("Relationships", "http://schemas.openxmlformats.org/package/2006/relationships");
        foreach (var (id, type, target) in relations)
            Empty(w, "Relationship", ("Id", id), ("Type", Relationships + "/" + type), ("Target", target));
        w.WriteEndElement();
    }
    static void Styles(XmlWriter w)
    {
        w.WriteStartElement("styleSheet", Spreadsheet);
        w.WriteStartElement("numFmts"); w.WriteAttributeString("count", "1");
        Empty(w, "numFmt", ("numFmtId", "164"), ("formatCode", "yyyy-mm-dd hh:mm:ss \"UTC\"")); w.WriteEndElement();
        w.WriteStartElement("fonts"); w.WriteAttributeString("count", "4");
        foreach (var (size, bold, color) in new[] { (11, false, "FF182230"), (11, true, "FFFFFFFF"), (15, true, "FF182230"), (10, false, "FF536274") })
        {
            w.WriteStartElement("font"); Empty(w, "sz", ("val", size.ToString(Invariant)));
            Empty(w, "name", ("val", "Arial")); Empty(w, "color", ("rgb", color)); if (bold) Empty(w, "b"); w.WriteEndElement();
        }
        w.WriteEndElement(); w.WriteStartElement("fills"); w.WriteAttributeString("count", "4");
        foreach (var (pattern, color) in new[] { ("none", ""), ("gray125", ""), ("solid", "FF24364B"), ("solid", "FFF0F4F8") })
        {
            w.WriteStartElement("fill"); w.WriteStartElement("patternFill"); w.WriteAttributeString("patternType", pattern);
            if (color != "") { Empty(w, "fgColor", ("rgb", color)); Empty(w, "bgColor", ("indexed", "64")); }
            w.WriteEndElement(); w.WriteEndElement();
        }
        w.WriteEndElement(); w.WriteStartElement("borders"); w.WriteAttributeString("count", "1"); w.WriteStartElement("border");
        foreach (var edge in new[] { "left", "right", "top", "bottom", "diagonal" }) Empty(w, edge);
        w.WriteEndElement(); w.WriteEndElement();
        w.WriteStartElement("cellStyleXfs"); w.WriteAttributeString("count", "1");
        Empty(w, "xf", ("numFmtId", "0"), ("fontId", "0"), ("fillId", "0"), ("borderId", "0")); w.WriteEndElement();
        w.WriteStartElement("cellXfs"); w.WriteAttributeString("count", "9");
        foreach (var (font, fill, format, align) in new[] { (0, 0, 49, "right"), (1, 2, 0, "center"), (0, 0, 3, "right"), (0, 0, 164, "right"),
            (2, 0, 0, "right"), (3, 0, 0, "right"), (0, 3, 49, "right"), (0, 3, 3, "right"), (0, 3, 164, "right") })
        {
            w.WriteStartElement("xf"); w.WriteAttributeString("numFmtId", format.ToString(Invariant));
            w.WriteAttributeString("fontId", font.ToString(Invariant)); w.WriteAttributeString("fillId", fill.ToString(Invariant));
            w.WriteAttributeString("borderId", "0"); w.WriteAttributeString("xfId", "0"); w.WriteAttributeString("applyNumberFormat", "1");
            w.WriteAttributeString("applyAlignment", "1");
            Empty(w, "alignment", ("horizontal", align), ("vertical", "center"), ("readingOrder", "2"), ("wrapText", "0")); w.WriteEndElement();
        }
        w.WriteEndElement(); w.WriteStartElement("cellStyles"); w.WriteAttributeString("count", "1");
        Empty(w, "cellStyle", ("name", "Normal"), ("xfId", "0"), ("builtinId", "0")); w.WriteEndElement(); w.WriteEndElement();
    }
}

