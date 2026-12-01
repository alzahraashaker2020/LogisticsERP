using System.IO.Compression;
using System.Xml;
using ClosedXML.Excel;
using LogisticsERP.Application.MasterData;
using Microsoft.AspNetCore.DataProtection;
namespace LogisticsERP.Data.Workbooks;

public sealed class MasterTokenProtector : IMasterTokenProtector
{
    readonly IDataProtector protector;
    public MasterTokenProtector(IDataProtectionProvider provider,string connectionString)
    {var identity=new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(connectionString);protector=provider.CreateProtector("LogisticsERP.MasterData.v1",identity.DataSource,identity.InitialCatalog);}
    public string Protect<T>(T value)=>protector.CreateProtector(typeof(T).FullName!).Protect(System.Text.Json.JsonSerializer.Serialize(value));
    public T Unprotect<T>(string token)
    { try { if(string.IsNullOrEmpty(token)||token.Length>20_000_000)throw new ArgumentException(); return System.Text.Json.JsonSerializer.Deserialize<T>(protector.CreateProtector(typeof(T).FullName!).Unprotect(token))!; } catch(Exception e) when(e is not OutOfMemoryException) {throw new ArgumentException("ملف التحقق غير صالح أو انتهت صلاحيته؛ أعد رفع الملف.");} }
}
public sealed class MasterWorkbook : IMasterWorkbook
{
    static readonly string[] MetaHeaders=["معرف السجل","نسخة السجل"];
    static XLWorkbook Create(MasterDefinition d,long company)
    {
        var wb=new XLWorkbook();var data=wb.AddWorksheet("البيانات");data.RightToLeft=true;data.SheetView.FreezeRows(1);
        var headers=MetaHeaders.Concat(d.Fields.Select(x=>x.Label)).ToArray();
        for(var i=0;i<headers.Length;i++){data.Cell(1,i+1).Value=headers[i];data.Column(i+1).Width=i==1?22:28;}
        data.Range(1,1,2001,headers.Length).Style.NumberFormat.Format="@";
        data.Range(1,1,1,headers.Length).Style.Fill.BackgroundColor=XLColor.FromHtml("#142B45");
        data.Range(1,1,1,headers.Length).Style.Font.FontColor=XLColor.White;data.Row(1).Style.Font.Bold=true;
        var meta=wb.AddWorksheet("_schema");meta.Cell(1,1).Value="LOGISTICS_MASTER_V1";meta.Cell(2,1).Value=d.Kind;meta.Cell(3,1).Value=company.ToString();meta.Visibility=XLWorksheetVisibility.VeryHidden;
        var notes=wb.AddWorksheet("تعليمات");notes.RightToLeft=true;notes.Column(1).Width=110;
        string[] text=["قالب "+d.Label,"الحد الأقصى 2000 صف. الخلايا البيضاء للإدخال. لا تغيّر عناوين الأعمدة أو معرفات السجلات أو نسخها.","الكود داخل الشركة يحدد السجل، وكود المخزن داخل فرعه. كود السجل وفرع المخزن لا يتغيران. نقل المندوب لفرع آخر غير متاح.","الخلايا الاختيارية الفارغة تحافظ على القيمة الحالية. اكتب [مسح] لمسح قيمة اختيارية. نعم/لا تحددان الحالة.","الفروع المرتبطة والتغطية: اختر من القائمة أو أدخل عدة أكواد مفصولة بالفاصلة المنقوطة ;. لا يحتاج Excel إلى ماكرو.","التغطية بصيغة كود المحافظة/كود المنطقة. كود المحافظة/* يعني كل المناطق. لن تُنشأ فروع أو مناطق تلقائيًا.","الأكواد والهواتف والمعرفات نصوص؛ لا تحولها لأرقام حتى لا تفقد الأصفار. الصيغ غير مسموحة في خلايا البيانات.","تحقق من الملف ثم راجع المعاينة واحفظ. الصفوف السليمة تحفظ وحدها. ملف الأخطاء يحتوي فقط على صفوف لم يتم حفظها.","عدم وجود سجل في الملف لا يحذفه أو يعطله. الصفوف المطابقة بلا تغيير لا تتكرر؛ الصفوف المعدلة تُحدث."];
        if(d.Kind.StartsWith("pricing-",StringComparison.Ordinal))text=["قالب تسعير الجهة المحددة فقط؛ أسعار المندوب موحدة للشركة.","اختر المحافظة والمنطقة من القائمة. الرسوم رقم بدون فواصل آلاف، بمنزلتين عشريتين كحد أقصى.","التوقيت UTC مثل 2026-10-20T08:00:00Z. البداية مشمولة والنهاية غير مشمولة. النهاية الفارغة تعني فترة مفتوحة.","احتفظ بمعرف السعر ونسخته عند تعديل السعر المستقبلي. المنطقة وبداية السريان لا تتغيران لسعر موجود.","السعر الذي بدأ سريانه لا يُعدل؛ أضف فترة مستقبلية جديدة واختر نعم للاستبدال ليُغلق السابق عند بدايتها.","الصف المطابق لا يتكرر. الصف الجديد يُضاف. الصفوف المكررة والمتداخلة والمحتوية على صيغ تُرفض.","تحقق ثم احفظ الصفوف السليمة. ملف الأخطاء يحتوي فقط الصفوف غير المحفوظة ويمكن تصحيحها وإعادة رفعه.","الحد الأقصى 2000 صف و8 ميجابايت. عدم وجود سعر في الملف لا يحذفه. القالب مرتبط بالشركة والجهة."];
        if(d.Kind.StartsWith("shipment-excel-",StringComparison.Ordinal))text=["قالب العملية المحددة والشركة الحالية فقط. الحد الأقصى 100 شحنة و8 ميجابايت.","اختر المراجع من القوائم. الفرع والمخزن والطرف يجب أن يكونوا نشطين وفي نطاق الحساب، والطرف يغطي منطقة الشحنة.","في الإنشاء: رقم طلب التاجر مطلوب كنص، وهو يمنع تكرار الشحنة داخل التاجر. الهاتف كنص للحفاظ على الأصفار.","الإنشاء لا يعدل شحنة موجودة. الطلب الموجود بنفس البيانات يُتخطى؛ اختلاف بياناته يرفض الصف.","احتفظ بمعرف الشحنة ونسختها في عمليات الاستلام والفرز والإسناد. رقم الشحنة المعطى يدويًا يُراجع بنسخته الحالية عند التحقق.","الشحنة تغيرت بعد التحقق: الصف يُرفض. العملية المطابقة المنفذة تُتخطى ولا تُسجل مرة ثانية.","تحقق من الملف ثم نفذ الصفوف السليمة. الصفوف غير المنفذة تنزل وحدها مع السبب ورقم الصف الأصلي.","السعر يُعرض عند التحقق للإنشاء والإسناد ويُثبت وقت التنفيذ؛ إذا تغير السعر أعد التحقق.","لا صيغ أو ماكرو أو روابط خارجية. عدم وجود شحنة في الملف لا يحذفها أو يغير حالتها. لا تُنشأ جهات أو مناطق تلقائيًا."];
        for(var i=0;i<text.Length;i++){notes.Cell(i+1,1).Value=text[i];notes.Row(i+1).Height=42;}notes.Range(1,1,text.Length,1).Style.Alignment.WrapText=true;
        return wb;
    }
    static byte[] Bytes(XLWorkbook wb){using var stream=new MemoryStream();wb.SaveAs(stream);return stream.ToArray();}
    static void Row(IXLWorksheet data,MasterDefinition d,int n,MasterInput row)
    {
        data.Cell(n,1).Value=row.Values.GetValueOrDefault("_originalId",row.Id?.ToString()??"");data.Cell(n,2).Value=row.Version??"";
        for(var i=0;i<d.Fields.Length;i++){var f=d.Fields[i];var value=row.Values.GetValueOrDefault(f.Key,"");data.Cell(n,i+3).Value=f.Type=="boolean"?value=="true"?"نعم":value=="false"?"لا":value:value;}
    }
    public byte[] Template(MasterDefinition d,long company,MasterSnapshot snapshot)
    {
        if(snapshot.Records.Length>2000)throw new ArgumentException("القالب يدعم 2000 سجل في الدفعة. قلل نطاق البيانات أولًا.");
        using var wb=Create(d,company);var data=wb.Worksheet("البيانات");var lookup=wb.AddWorksheet("الاختيارات");lookup.RightToLeft=true;
        var listColumn=1;
        foreach(var f in d.Fields)
        {
            var options=f.Type switch {"boolean"=>["نعم","لا"],"branch" or "branches"=>snapshot.Branches.Where(x=>x.IsActive).Select(x=>x.Label).ToArray(),"coverage"=>snapshot.Coverage.Where(x=>x.IsActive).Select(x=>x.Label).ToArray(),_=>snapshot.Options?.GetValueOrDefault(f.Key,[])?.Where(x=>x.IsActive).Select(x=>x.Label).ToArray()??[]};
            if(options.Length==0)continue;
            lookup.Cell(1,listColumn).Value=f.Label;lookup.Column(listColumn).Width=45;
            for(var i=0;i<options.Length;i++)lookup.Cell(i+2,listColumn).Value=options[i];
            var range=lookup.Range(2,listColumn,options.Length+1,listColumn);range.AddToNamed("List_"+f.Key);
            var validation=data.Range(2,Array.IndexOf(d.Fields,f)+3,2001,Array.IndexOf(d.Fields,f)+3).CreateDataValidation();
            validation.List("List_"+f.Key);validation.IgnoreBlanks=true;validation.InCellDropdown=true;validation.ShowErrorMessage=true;
            validation.ErrorTitle="راجع القيمة";validation.ErrorMessage=f.Type is "branches" or "coverage"?"يمكن اختيار قيمة واحدة أو إدخال أكواد متعددة مفصولة بـ ;. سيتم التحقق منها عند الرفع.":"اختر من القائمة. للقيمة الاختيارية يمكنك استخدام [مسح].";
            // Warning permits multiple references and explicit clearing without macros. Server verification is authoritative.
            validation.ErrorStyle=XLErrorStyle.Warning;listColumn++;
        }
        for(var i=0;i<snapshot.Records.Length;i++)
        {
            var r=snapshot.Records[i];var values=new Dictionary<string,string>(r.Values);
            foreach(var f in d.Fields.Where(f=>f.Type is "branch" or "branches" or "coverage" || snapshot.Options?.ContainsKey(f.Key)==true))
            {
                var value=values[f.Key];if(value.Length==0||value.Contains(';'))continue;
                var option=(f.Type=="coverage"?snapshot.Coverage:f.Type is "branch" or "branches"?snapshot.Branches:snapshot.Options?.GetValueOrDefault(f.Key,[])??[]).FirstOrDefault(x=>x.Value==value);
                if(option is not null)values[f.Key]=option.Label;
            }
            Row(data,d,i+2,new(i+2,values,r.Id,r.Version));
        }
        data.Range(1,1,Math.Max(2,snapshot.Records.Length+1),d.Fields.Length+2).SetAutoFilter();
        return Bytes(wb);
    }
    public MasterInput[] Read(MasterDefinition d,long company,byte[] bytes)
    {
        if(bytes.Length==0||bytes.Length>8_000_000)throw new ArgumentException("ملف Excel مطلوب، بحد أقصى 8 ميجابايت.");
        try
        {
            using(var zip=new ZipArchive(new MemoryStream(bytes),ZipArchiveMode.Read))
            {
                if(zip.Entries.Count>300||zip.Entries.Sum(x=>x.Length)>40_000_000||zip.Entries.Any(x=>x.FullName.Contains("externalLinks",StringComparison.OrdinalIgnoreCase)||x.FullName.EndsWith("vbaProject.bin",StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("ملف غير آمن أو أكبر من الحدود المسموحة.");
                var cells=0;var styles=0;var merges=0;
                foreach(var entry in zip.Entries.Where(x=>x.FullName.EndsWith(".xml",StringComparison.OrdinalIgnoreCase)||x.FullName.EndsWith(".rels",StringComparison.OrdinalIgnoreCase)))
                {
                    using var reader=XmlReader.Create(entry.Open(),new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=40_000_000,CloseInput=true});
                    while(reader.Read())
                    {
                        if(reader.NodeType!=XmlNodeType.Element)continue;
                        if(reader.Depth>64 || reader.LocalName=="c" && ++cells>200_000 || reader.LocalName=="xf" && ++styles>5000 || reader.LocalName=="mergeCell" && ++merges>5000 || reader.LocalName=="Relationship" && string.Equals(reader.GetAttribute("TargetMode"),"External",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("محتوى الملف أو روابطه يتجاوز الحدود المسموحة.");
                    }
                }
            }
            using var wb=new XLWorkbook(new MemoryStream(bytes));
            if(!wb.TryGetWorksheet("_schema",out var meta)||meta.Range(1,1,3,1).Cells().Any(x=>x.HasFormula)||meta.Cell(1,1).GetString()!="LOGISTICS_MASTER_V1"||meta.Cell(2,1).GetString()!=d.Kind||meta.Cell(3,1).GetString()!=company.ToString())throw new ArgumentException("استخدم قالب الصفحة والشركة الصحيحين.");
            if(!wb.TryGetWorksheet("البيانات",out var data))throw new ArgumentException("ورقة البيانات غير موجودة.");
            var expected=MetaHeaders.Concat(d.Fields.Select(x=>x.Label)).ToArray();
            for(var i=0;i<expected.Length;i++)if(data.Cell(1,i+1).HasFormula||data.Cell(1,i+1).GetString()!=expected[i])throw new ArgumentException("عناوين الأعمدة غير صحيحة؛ نزّل القالب من الصفحة.");
            var lastColumn=data.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber()??expected.Length;
            var seen=expected.ToHashSet();
            for(var col=expected.Length+1;col<=lastColumn;col++)
            {var cell=data.Cell(1,col);if(cell.HasFormula)throw new ArgumentException("عناوين الأعمدة لا تقبل صيغًا.");var header=cell.GetString();if(!seen.Add(header)||header is not ("رقم الصف الأصلي" or "سبب عدم الحفظ"))throw new ArgumentException("يوجد عمود مكرر أو غير معروف في الملف.");}
            var last=data.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber()??1;if(last>2001)throw new ArgumentException("الحد الأقصى 2000 صف في الملف.");
            var result=new List<MasterInput>();long totalText=0;
            for(var n=2;n<=last;n++)
            {
                if(data.Range(n,1,n,expected.Length).Cells().All(x=>!x.HasFormula&&x.IsEmpty()))continue;
                string? error=null;var values=new Dictionary<string,string>();
                for(var i=0;i<d.Fields.Length;i++)
                {
                    var cell=data.Cell(n,i+3);var f=d.Fields[i];var text=cell.HasFormula?"="+cell.FormulaA1:cell.GetFormattedString();
                    if(cell.HasFormula)error="الصيغ غير مسموحة؛ أدخل القيمة كنص.";
                    if(!cell.HasFormula&&cell.DataType==XLDataType.Number && f.Key is "code" or "mobile" or "orderNo" or "tracking" or "nationalId" or "taxNo" or "commercialRegistrationNo")error="أدخل الأكواد والهواتف والمعرفات كنص للحفاظ على الأصفار في بدايتها.";
                    if(text.Length>31_000)error="قيمة الخلية أطول من الحد المسموح.";
                    totalText+=text.Length;values[f.Key]=text.Length>31_000?text[..31_000]:text;
                }
                var idCell=data.Cell(n,1);var versionCell=data.Cell(n,2);
                var idText=idCell.HasFormula?"="+idCell.FormulaA1:idCell.GetString();var version=versionCell.HasFormula?"="+versionCell.FormulaA1:versionCell.GetString();
                totalText+=idText.Length+version.Length;
                long? id=null;if(idText.Length>0){if(long.TryParse(idText,out var parsed)&&parsed>0)id=parsed;else{error="معرف السجل غير صالح.";values["_originalId"]=idText.Length>128?idText[..128]:idText;}}
                if(idCell.HasFormula||versionCell.HasFormula)error="معرف السجل ونسخته لا يقبلان صيغًا.";
                if(version.Length>128){version=version[..128];error="نسخة السجل أطول من الحد المسموح.";}
                result.Add(new(n,values,id,version,error));
            }
            if(totalText>1_000_000)throw new ArgumentException("محتوى الملف أكبر من الحد المسموح. قسّم البيانات إلى ملفات أصغر.");
            return result.ToArray();
        }
        catch(ArgumentException){throw;}
        catch(Exception e)when(e is not OutOfMemoryException){throw new ArgumentException("تعذر قراءة الملف؛ يجب أن يكون Excel بصيغة .xlsx من قالب النظام.");}
    }
    public byte[] Errors(MasterDefinition d,long company,MasterInput[] rows)
    {
        using var wb=Create(d,company);var data=wb.Worksheet("البيانات");var first=d.Fields.Length+3;
        data.Cell(1,first).Value="رقم الصف الأصلي";data.Cell(1,first+1).Value="سبب عدم الحفظ";data.Column(first+1).Width=70;
        for(var i=0;i<rows.Length;i++){Row(data,d,i+2,rows[i]);data.Cell(i+2,first).Value=rows[i].Row;data.Cell(i+2,first+1).Value=rows[i].Error??"";}
        data.Range(2,first+1,Math.Max(2,rows.Length+1),first+1).Style.Alignment.WrapText=true;
        data.Range(1,1,Math.Max(2,rows.Length+1),first+1).SetAutoFilter();return Bytes(wb);
    }
}


