using System.Globalization;
using LogisticsERP.Application.MasterData;
namespace LogisticsERP.Application.Pricing;

public sealed record PricingImportSnapshot(bool OwnerActive, PriceInfo[] Prices, MasterOption[] Areas);
public sealed record PricingImportRow(MasterInput Input, PriceRequest? Request, long? Id, string? Version, string Status, string? Message);
public sealed record PricingImportPlan(long Company,long Actor,PriceKind Kind,long Owner,DateTimeOffset Expires,PricingImportRow[] Rows);
public sealed record PricingImportPreview(string Token,PricingImportRow[] Rows);
public sealed record PricingImportErrors(long Company,long Actor,PriceKind Kind,long Owner,DateTimeOffset Expires,MasterInput[] Rows);
public interface IPricingImportRepository {
 Task<PricingImportSnapshot> GetAllPricingImportDataAsync(PriceKind kind,long company,long owner,CancellationToken ct);
 Task<MasterRowResult> SavePricingImportRowAsync(PricingImportPlan plan,PricingImportRow row,CancellationToken ct);
}
public sealed class PricingImportService(IPricingImportRepository repository,IMasterWorkbook workbook,IMasterTokenProtector protector,LogisticsERP.Application.Security.AuthService auth) {
 public static MasterDefinition Definition(PriceKind kind,long owner)=>new($"pricing-{kind}-{owner}","أسعار "+kind,"","",[
  new("area","المحافظة / المنطقة",300,true,"coverage"),new("fee","الرسوم",30,true),
  new("from","بداية السريان UTC",40,true),new("to","نهاية السريان UTC",40),new("replace","استبدال السعر المفتوح",5,false,"boolean")]);
 static string Instant(DateTimeOffset d)=>d.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture);
 public async Task<byte[]> DownloadTemplateAsync(PriceKind kind,long company,long owner,bool empty,CancellationToken ct) {
  var snapshot=await repository.GetAllPricingImportDataAsync(kind,company,owner,ct);
  var records=empty?[]:snapshot.Prices.Select(p=>new MasterRecord(p.Id,new(){["area"]=snapshot.Areas.FirstOrDefault(a=>a.Value.StartsWith(p.GovernorateId+"/"+p.AreaId+"|",StringComparison.Ordinal))?.Value??"",["fee"]=p.Fee.ToString(CultureInfo.InvariantCulture),["from"]=Instant(p.EffectiveFrom),["to"]=p.EffectiveTo is null?"":Instant(p.EffectiveTo.Value),["replace"]="false"},p.RowVersion)).ToArray();
  return workbook.Template(Definition(kind,owner),company,new(records,[],snapshot.Areas));
 }
 static DateTimeOffset ParseInstant(string text) {
  if(!System.Text.RegularExpressions.Regex.IsMatch(text,@"(?:Z|[+-]\d{2}:\d{2})$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)||!DateTimeOffset.TryParse(text,CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)||d.Ticks%TimeSpan.TicksPerSecond!=0)throw new ArgumentException("التاريخ مطلوب بصيغة 2026-10-20T08:00:00Z أو بفارق توقيت صريح، بدون أجزاء ثانية.");
  return d.ToUniversalTime();
 }
 public static bool Same(PriceInfo p,PriceRequest r)=>p.GovernorateId==r.GovernorateId&&p.AreaId==r.AreaId&&p.Fee==r.Fee&&p.EffectiveFrom==r.EffectiveFrom&&p.EffectiveTo==r.EffectiveTo&&p.IsActive;
 public static string? Conflict(PriceInfo[] prices,PriceRequest request,long? id)=>prices.Any(p=>p.IsActive&&p.Id!=id&&p.Id!=request.ReplacePriceId&&p.AreaId==request.AreaId&&p.GovernorateId==request.GovernorateId&&(request.EffectiveTo is null||p.EffectiveFrom<request.EffectiveTo)&&(p.EffectiveTo is null||p.EffectiveTo>request.EffectiveFrom))?"فترة السعر تتداخل مع سعر نشط؛ استخدم الاستبدال المستقبلي أو راجع التواريخ.":null;
 public async Task<PricingImportPreview> VerifyWorkbookAsync(PriceKind kind,long company,long actor,long owner,byte[] bytes,CancellationToken ct) {
  var input=workbook.Read(Definition(kind,owner),company,bytes);if(input.Length==0)throw new ArgumentException("الملف لا يحتوي صفوف بيانات.");
  var snapshot=await repository.GetAllPricingImportDataAsync(kind,company,owner,ct);var rows=new List<PricingImportRow>();
  foreach(var row in input) {
   try {
    if(row.Error is not null)throw new ArgumentException(row.Error);if(!snapshot.OwnerActive)throw new ArgumentException("الشركة أو الجهة غير نشطة.");
    var values=row.Values;var option=snapshot.Areas.FirstOrDefault(a=>a.Label==values["area"].Trim()||a.Value==values["area"].Trim()||a.Value.Split('|').Last()==values["area"].Trim());
    if(option is null||!option.IsActive)throw new ArgumentException("اختر محافظة ومنطقة نشطتين من قائمة القالب.");
    var key=option.Value.Split('|')[0].Split('/');
    if(!decimal.TryParse(values["fee"],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var fee)||fee<0||fee>999999999999m||decimal.Round(fee,2)!=fee)throw new ArgumentException("الرسوم رقم موجب أو صفر بحد أقصى منزلتين عشريتين، بدون فواصل آلاف.");
    var from=ParseInstant(values["from"].Trim());var to=string.IsNullOrWhiteSpace(values["to"])?(DateTimeOffset?)null:ParseInstant(values["to"].Trim());if(to<=from)throw new ArgumentException("نهاية الفترة يجب أن تكون بعد بدايتها.");
    var replace=values["replace"].Trim();if(replace is not("" or "لا" or "false" or "نعم" or "true"))throw new ArgumentException("الاستبدال يقبل نعم أو لا.");
    var req=new PriceRequest(int.Parse(key[0]),int.Parse(key[1]),fee,from,to);
    var match=row.Id.HasValue?snapshot.Prices.SingleOrDefault(p=>p.Id==row.Id):snapshot.Prices.SingleOrDefault(p=>p.GovernorateId==req.GovernorateId&&p.AreaId==req.AreaId&&p.EffectiveFrom==from&&p.IsActive);
    if(row.Id.HasValue&&match is null)throw new ArgumentException("معرف السعر لا يخص هذه الجهة.");
    if(match is not null&&Same(match,req)){rows.Add(new(row,req,match.Id,match.RowVersion,"UNCHANGED","مطابق؛ لن يتكرر."));continue;}
    if(match is not null){
     if(row.Id is null||row.Version!=match.RowVersion)throw new ArgumentException("لتعديل سعر موجود نزّل القالب الحالي واحتفظ بمعرف السعر ونسخته.");
     if(match.EffectiveFrom<=DateTimeOffset.UtcNow||!match.IsActive)throw new ArgumentException("السعر بدأ سريانه أو غير نشط؛ أضف فترة مستقبلية جديدة بدل تغيير التاريخ.");
     if(match.EffectiveFrom!=from||match.AreaId!=req.AreaId||match.GovernorateId!=req.GovernorateId)throw new ArgumentException("لا تغير المنطقة أو بداية السريان لسعر موجود؛ أضف فترة جديدة.");
    } else if(replace is "نعم" or "true"){
     var previous=snapshot.Prices.Where(p=>p.IsActive&&p.AreaId==req.AreaId&&p.GovernorateId==req.GovernorateId&&p.EffectiveTo is null).ToArray();
     if(previous.Length!=1||from<=DateTimeOffset.UtcNow||from<=previous[0].EffectiveFrom)throw new ArgumentException("الاستبدال يحتاج سعرًا مفتوحًا واحدًا وبداية مستقبلية بعد بدايته.");
     req=req with{ReplacePriceId=previous[0].Id,ReplaceETag=previous[0].RowVersion};
    }
    var conflict=Conflict(snapshot.Prices,req,match?.Id);if(conflict is not null)throw new ArgumentException(conflict);
    rows.Add(new(row,req,match?.Id,match?.RowVersion,match is null?"CREATE":"UPDATE",null));
   }catch(ArgumentException e){rows.Add(new(row,null,row.Id,row.Version,"ERROR",e.Message));}catch(InvalidOperationException){rows.Add(new(row,null,row.Id,row.Version,"ERROR","توجد فترات قديمة متعارضة؛ راجع الأسعار."));}
  }
  // Every repeated identity or intersecting proposed period is rejected, so file order cannot choose a winner.
  for(var i=0;i<rows.Count;i++)for(var j=i+1;j<rows.Count;j++) {
   var a=rows[i];var b=rows[j];if(a.Request is null||b.Request is null)continue;
   var x=a.Request;var y=b.Request;
   if(a.Status=="UNCHANGED"&&a.Id==y.ReplacePriceId||b.Status=="UNCHANGED"&&b.Id==x.ReplacePriceId)continue;
   if(a.Id is not null&&a.Id==b.Id||x.AreaId==y.AreaId&&x.GovernorateId==y.GovernorateId&&(x.EffectiveTo is null||y.EffectiveFrom<x.EffectiveTo)&&(y.EffectiveTo is null||x.EffectiveFrom<y.EffectiveTo)) {
    rows[i]=a with{Status="ERROR",Message="صف مكرر أو فترة متداخلة داخل الملف."};rows[j]=b with{Status="ERROR",Message="صف مكرر أو فترة متداخلة داخل الملف."};
   }
  }
  var plan=new PricingImportPlan(company,actor,kind,owner,DateTimeOffset.UtcNow.AddMinutes(15),rows.ToArray());return new(protector.Protect(plan),plan.Rows);
 }
 public async Task<MasterOutcome> ImportWorkbookAsync(PriceKind kind,long company,long actor,long owner,string token,CancellationToken ct) {
  var plan=protector.Unprotect<PricingImportPlan>(token);Check(plan.Company,plan.Actor,plan.Kind,plan.Owner,plan.Expires,kind,company,actor,owner);
  var results=new List<MasterRowResult>();var errors=new List<MasterInput>();
  foreach(var row in plan.Rows){var prefix="PRICE_"+(kind==PriceKind.Merchant?"MERCHANTS":kind==PriceKind.Agent?"AGENTS":"COURIERS");var permitted=row.Status is "ERROR" or "UNCHANGED"||await auth.HasPermission(actor,company,prefix+"_CREATE",ct)&&(!row.Request!.ReplacePriceId.HasValue||await auth.HasPermission(actor,company,prefix+"_CLOSE",ct));var result=!permitted?new MasterRowResult(row.Input.Row,"ERROR","لا توجد صلاحية إضافة السعر أو إغلاق السعر المستبدل."):row.Status=="ERROR"?new MasterRowResult(row.Input.Row,"ERROR",row.Message):await repository.SavePricingImportRowAsync(plan,row,ct);results.Add(result);if(result.Status is "ERROR" or "UNKNOWN")errors.Add(row.Input with{Error=result.Message});}
  return new(results.ToArray(),errors.Count==0?null:protector.Protect(new PricingImportErrors(company,actor,kind,owner,DateTimeOffset.UtcNow.AddHours(1),errors.ToArray())));
 }
 public byte[] DownloadErrors(PriceKind kind,long company,long actor,long owner,string token){var e=protector.Unprotect<PricingImportErrors>(token);Check(e.Company,e.Actor,e.Kind,e.Owner,e.Expires,kind,company,actor,owner);return workbook.Errors(Definition(kind,owner),company,e.Rows);}
 static void Check(long c,long a,PriceKind k,long o,DateTimeOffset expires,PriceKind kind,long company,long actor,long owner){if(c!=company||a!=actor||k!=kind||o!=owner||expires<DateTimeOffset.UtcNow)throw new ArgumentException("التحقق انتهى أو يخص حسابًا أو جهة أخرى؛ أعد رفع الملف.");}
}

