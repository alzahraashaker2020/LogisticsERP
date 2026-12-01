using ClosedXML.Excel;
using LogisticsERP.Application.MasterData;
using LogisticsERP.Application.Shipments;
namespace LogisticsERP.Data.Workbooks;
public sealed class ActionExcelWorkbook(IMasterWorkbook workbook):IActionExcelWorkbook {
 public byte[] Template(ActionExcelDefinition d,long company,ActionExcelSnapshot snapshot){
  var choices=snapshot.Options.ToDictionary(p=>p.Key,p=>p.Value.Select(c=>new MasterOption(c.Value,c.Label,c.IsActive)).ToArray());var bytes=workbook.Template(ActionExcelDefinitions.Workbook(d),company,new(snapshot.Records,[],[],choices));using var wb=new XLWorkbook(new MemoryStream(bytes));var sheet=wb.Worksheet("البيانات");var keyColumn=Array.FindIndex(d.Fields,f=>f.Key=="key")+3;for(var row=2;row<=101;row++)sheet.Cell(row,keyColumn).Value=Guid.NewGuid().ToString();
  var notes=wb.Worksheet("تعليمات");notes.Clear(XLClearOptions.Contents);string[] text=[d.Label,"من 1 إلى 100 صف لكل إجراء، ملف .xlsx حتى 8 ميجابايت. اختر من القوائم واحتفظ بعناوين الأعمدة ومعرفات السجلات ونسخها.","معرف العملية ثابت لمنع تكرار الحركة أو المبلغ. نفس الملف يعاد رفعه بنفس المعرف؛ العملية الجديدة تحتاج قالبًا جديدًا بمعرفات جديدة. لا تنسخ المعرف لصف آخر.","الخلايا التي تحتوي فقط معرف العملية ولم تُملأ تُتجاهل. لا صيغ أو ماكرو أو روابط خارجية.","التحقق لا يحفظ شيئًا. راجع المعاينة والمبالغ ثم نفذ الصفوف السليمة؛ الصفوف غير المنفذة تنزل وحدها مع السبب.","المبالغ موجبة بمنزلتين عشريتين. موعد إعادة التوصيل بتوقيت صريح مثل 2026-11-20T08:00:00Z. فترات التسوية YYYY-MM-DD.","بنود العهدة: اختر بندًا أو أدخل أكواد G:رقم/F:رقم مفصولة بـ ;. القيمة الافتراضية كامل المتاح، وللتخصيص الجزئي اكتب G:123=50.00 أو F:124=10.00. تُعرض المبالغ في المعاينة ولا تقبل عهدة لطرف أو فرع مختلف.","كل صف دفع ينشئ مسودة مستقلة لتسوية واحدة؛ التأكيد/الإلغاء/العكس إجراءات مستقلة بقوالبها وصلاحياتها. الإنشاء لا يؤكد دفعًا أو استلام عهدة تلقائيًا.","تغير السجل أو المبلغ المتاح أو الصلاحيات بعد التحقق قد يرفض الصف؛ لا تتجاوز القواعد من Excel. لا تُحذف أو تُغير السجلات الغائبة أو المرفوضة.","المعاينة مربوطة بالشركة والحساب والإجراء ونطاق الفروع لمدة 15 دقيقة. عند فقدان الرد أعد تأكيد نفس الطلب قبل إنشاء طلب جديد."];
  for(var i=0;i<text.Length;i++){notes.Cell(i+1,1).Value=text[i];notes.Row(i+1).Height=48;}notes.Column(1).Width=110;notes.Range(1,1,text.Length,1).Style.Alignment.WrapText=true;using var output=new MemoryStream();wb.SaveAs(output);return output.ToArray();
 }
}

