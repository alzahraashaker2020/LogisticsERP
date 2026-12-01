using ClosedXML.Excel;
using LogisticsERP.Application.Reporting;
namespace LogisticsERP.Data.Workbooks;
public sealed class ReportWorkbook:IReportWorkbook {
 public byte[] CreateFinancial(string title,System.Text.Json.JsonElement data,long company,CancellationToken ct){
  if(data.TryGetProperty("totalCount",out var count)&&data.TryGetProperty("items",out var allRows)&&(count.GetInt64()>10000||count.GetInt64()!=allRows.GetArrayLength()))throw new InvalidOperationException("Incomplete financial export");
  using var book=new XLWorkbook();var meta=book.AddWorksheet("ملخص التقرير");meta.RightToLeft=true;meta.Cell(1,1).Value=title;meta.Cell(2,1).Value="الشركة";meta.Cell(2,2).Value=company.ToString();var row=3;
  void Write(IXLCell cell,System.Text.Json.JsonElement value){if(value.ValueKind==System.Text.Json.JsonValueKind.Number&&value.TryGetDecimal(out var money)){cell.Value=money;cell.Style.NumberFormat.Format="#,##0.00";}else cell.Value=value.ValueKind==System.Text.Json.JsonValueKind.String?value.GetString()??"":value.ToString();}
  foreach(var p in data.EnumerateObject()){ct.ThrowIfCancellationRequested();if(p.Value.ValueKind==System.Text.Json.JsonValueKind.Array){var sheet=book.AddWorksheet(p.Name=="items"?"التفاصيل":"تفاصيل إضافية");sheet.RightToLeft=true;var records=p.Value.EnumerateArray().ToArray();if(records.Length>10000)throw new InvalidOperationException("Export too large");if(records.Length==0){sheet.Cell(1,1).Value="لا توجد نتائج";continue;}var columns=records[0].EnumerateObject().Select(x=>x.Name).ToArray();for(var c=0;c<columns.Length;c++)sheet.Cell(1,c+1).Value=FinancialLabel(columns[c]);var n=2;foreach(var record in records){ct.ThrowIfCancellationRequested();for(var c=0;c<columns.Length;c++)if(record.TryGetProperty(columns[c],out var value))Write(sheet.Cell(n,c+1),value);n++;}sheet.Columns().Width=26;sheet.Row(1).Style.Font.Bold=true;sheet.SheetView.FreezeRows(1);sheet.Range(1,1,n-1,columns.Length).SetAutoFilter();}else {meta.Cell(row,1).Value=FinancialLabel(p.Name);Write(meta.Cell(row,2),p.Value);row++;}}
  meta.Columns().Width=36;using var stream=new MemoryStream();book.SaveAs(stream);return stream.ToArray();
 }
 static string FinancialLabel(string key)=>new Dictionary<string,string>{["openingBalance"]="الرصيد الافتتاحي",["closingBalance"]="الرصيد الختامي",["credits"]="إجمالي الدائن",["debits"]="إجمالي المدين",["goodsCollected"]="تحصيل البضاعة",["shippingFeesCollected"]="تحصيل رسوم الشحن",["goodsHandedOver"]="البضاعة المسلمة نقديًا",["shippingFeesHandedOver"]="رسوم الشحن المسلمة",["netCashPayments"]="صافي المدفوعات النقدية",["netBankPayments"]="صافي المدفوعات البنكية",["cashCustomerRefunds"]="رد العملاء نقدًا",["bankCustomerRefunds"]="رد العملاء بنكيًا",["recordedCashMovement"]="حركة النقدية المسجلة",["currentUnhandedGoods"]="تحصيل بضاعة غير مسلّم حاليًا",["currentUnhandedShipping"]="رسوم غير مسلمة حاليًا",["from"]="من",["to"]="إلى",["totalCount"]="عدد النتائج",["id"]="الرقم",["postedAt"]="التاريخ UTC",["debit"]="مدين",["credit"]="دائن",["runningBalance"]="الرصيد المتحرك",["type"]="نوع القيد",["shipmentId"]="الشحنة",["code"]="كود المشكلة",["entityType"]="نوع السجل",["entityId"]="رقم السجل",["expected"]="المتوقع",["actual"]="الفعلي",["difference"]="الفرق",["explanation"]="التوضيح",["isConsistent"]="المطابقة سليمة",["timeZone"]="التوقيت",["accountId"]="الحساب"}.GetValueOrDefault(key,key);
 public byte[] CreateDetailed(string title,DetailedReportPage data,DetailedReportQuery query,long company,string[] amounts,CancellationToken ct) {
  if(data.Items.Count!=data.TotalCount||data.TotalCount>10000)throw new InvalidOperationException("Incomplete export");
  using var book=new XLWorkbook();var sheet=book.AddWorksheet("التقرير");sheet.RightToLeft=true;
  string[] labels=["الرقم","المرجع","التاريخ UTC","رقم الشحنة","رقم التتبع","الفرع","التاجر","المحافظة","المنطقة","الحساب","نوع الجهة","رقم الجهة","الحالة","طريقة الدفع",..amounts];
  for(var c=0;c<labels.Length;c++)sheet.Cell(1,c+1).Value=labels[c];
  var row=2;
  foreach(var x in data.Items){ct.ThrowIfCancellationRequested();
   object?[] values=[x.Id,x.Reference,x.AtUtc,x.ShipmentId,x.TrackingNo,x.BranchId,x.MerchantId,x.GovernorateId,x.AreaId,x.AccountId,x.HolderType,x.HolderId,x.Status,x.Method,x.Amount,x.SecondAmount,x.ThirdAmount];
   for(var c=0;c<values.Length;c++){var cell=sheet.Cell(row,c+1);switch(values[c]){case decimal money:cell.Value=money;cell.Style.NumberFormat.Format="#,##0.00";break;case DateTime date:cell.Value=date;cell.Style.DateFormat.Format="yyyy-mm-dd hh:mm:ss";break;default:cell.Value=values[c]?.ToString()??"";break;}}
   row++;
  }
  sheet.Range(1,1,Math.Max(1,row-1),labels.Length).SetAutoFilter();sheet.SheetView.FreezeRows(1);sheet.Columns().Width=24;sheet.Row(1).Style.Font.Bold=true;
  var meta=book.AddWorksheet("الفلاتر والإجماليات");meta.RightToLeft=true;
  (string,object?)[] metadata=[("التقرير",title),("الشركة",company),("التوقيت","UTC"),("تاريخ الاستخراج",data.GeneratedAtUtc.ToString("O")),("الفلاتر",System.Text.Json.JsonSerializer.Serialize(query)),("عدد النتائج",data.TotalCount),(amounts[0],data.TotalAmount),(amounts[1],data.TotalSecondAmount),(amounts[2],data.TotalThirdAmount)];
  row=1;foreach(var (label,value)in metadata){meta.Cell(row,1).Value=label;if(value is decimal number)meta.Cell(row,2).Value=number;else meta.Cell(row,2).Value=value?.ToString()??"";row++;}meta.Columns().Width=35;meta.Column(2).Width=90;
  using var stream=new MemoryStream();book.SaveAs(stream);return stream.ToArray();
 }
}
