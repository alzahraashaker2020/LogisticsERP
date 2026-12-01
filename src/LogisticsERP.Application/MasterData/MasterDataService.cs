using System.Net.Mail;
namespace LogisticsERP.Application.MasterData;
public sealed class MasterDataService(IMasterRepository repository, IMasterWorkbook workbook, IMasterTokenProtector protector,LogisticsERP.Application.Security.AuthService auth)
{
    public Task<MasterSnapshot> GetAllMasterDataAsync(string kind, long company, CancellationToken ct) => repository.GetAllMasterDataAsync(kind, company, ct);
    public async Task<byte[]> DownloadTemplateAsync(string kind, long company, CancellationToken ct,string? search=null,bool? isActive=null,bool empty=false)
    {
        if(search?.Length>200)throw new ArgumentException("البحث أطول من الحد المسموح.");
        var snapshot=await repository.GetAllMasterDataAsync(kind,company,ct);
        var filtered=empty?Array.Empty<MasterRecord>():snapshot.Records.Where(r=>(isActive is null || r.Values["isActive"]==isActive.Value.ToString().ToLowerInvariant()) && (string.IsNullOrWhiteSpace(search) || r.Values.Values.Any(v=>v.Contains(search.Trim(),StringComparison.OrdinalIgnoreCase)))).ToArray();
        return workbook.Template(MasterDefinitions.Get(kind),company,snapshot with{Records=filtered});
    }
    public async Task<MasterPreview> VerifyWorkbookAsync(string kind, long company, long actor, byte[] bytes, CancellationToken ct)
    {
        var d = MasterDefinitions.Get(kind); var inputs = workbook.Read(d, company, bytes);
        if (inputs.Length == 0) throw new ArgumentException("الملف لا يحتوي على بيانات.");
        var plan = await BuildPlanAsync(d, company, actor, inputs, Guid.NewGuid(), ct);
        return new(protector.Protect(plan), plan.Rows);
    }
    async Task<MasterPlan> BuildPlanAsync(MasterDefinition d, long company, long actor, MasterInput[] inputs, Guid key, CancellationToken ct)
    {
        var snapshot = await repository.GetAllMasterDataAsync(d.Kind, company, ct);
        var byId=snapshot.Records.ToDictionary(x=>x.Id);
        var byCode=snapshot.Records.GroupBy(x=>MasterDefinitions.Key(d,x.Values),StringComparer.OrdinalIgnoreCase).ToDictionary(x=>x.Key,x=>x.First(),StringComparer.OrdinalIgnoreCase);
        var rows = inputs.Select(input => Prepare(d, input, snapshot,byId,byCode)).ToArray();
        foreach (var group in rows.Where(x => !string.IsNullOrEmpty(x.Values.GetValueOrDefault("code")) && (d.Kind!="warehouses" || !string.IsNullOrEmpty(x.Values.GetValueOrDefault("branchCode")))).GroupBy(x => MasterDefinitions.Key(d, x.Values), StringComparer.OrdinalIgnoreCase).Where(x => x.Count() > 1))
        {
            var members = group.ToArray(); var conflict = members.Any(x => !Same(x.Values, members[0].Values) || x.Id != members[0].Id || x.Version != members[0].Version);
            if(!conflict && members.Any(x=>x.Status=="ERROR"))continue;
            foreach (var item in conflict ? members : members.Skip(1))
            { var index = Array.IndexOf(rows, item); rows[index] = item with { Status = conflict ? "ERROR" : "DUPLICATE", Message = conflict ? "نفس الكود مكرر بقيم مختلفة داخل الملف؛ لم يتم حفظ أي صف من المجموعة." : "صف مطابق مكرر داخل الملف." }; }
        }
        return new(company, actor, d.Kind, key, DateTimeOffset.UtcNow.AddMinutes(20), rows);
    }
    static string Ref(string value) => value.Split(" — ", StringSplitOptions.None)[0].Trim();
    static string List(string value) => string.Join(';', value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(Ref).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase));
    static bool Same(Dictionary<string,string> left, Dictionary<string,string> right) => left.Count == right.Count && left.All(x => right.TryGetValue(x.Key, out var value) && (x.Key=="code" ? string.Equals(value,x.Value,StringComparison.OrdinalIgnoreCase) : value==x.Value));
    static MasterPlannedRow Prepare(MasterDefinition d, MasterInput input, MasterSnapshot snapshot,Dictionary<long,MasterRecord> byId,Dictionary<string,MasterRecord> byCode)
    {
        var values = d.Fields.ToDictionary(f => f.Key, f => input.Values.GetValueOrDefault(f.Key, "").Trim());
        MasterPlannedRow Error(string reason) => new(input, values, input.Id, input.Version, "ERROR", reason);
        if (input.Error is not null) return Error(input.Error);
        foreach(var f in d.Fields.Where(f => f.Type is "branch" or "branches" or "coverage"))
        {
            var options=f.Type=="coverage"?snapshot.Coverage:snapshot.Branches;
            var selected=options.FirstOrDefault(o=>o.Label.Equals(values[f.Key],StringComparison.OrdinalIgnoreCase));
            values[f.Key]=selected?.Value ?? (f.Type=="branch"?Ref(values[f.Key]):List(values[f.Key]));
        }
        var existing = input.Id.HasValue ? byId.GetValueOrDefault(input.Id.Value) : byCode.GetValueOrDefault(MasterDefinitions.Key(d,values));
        if(input.Id.HasValue && existing is null) return Error("السجل غير موجود ضمن نطاق حسابك.");
        if(existing is not null && (!values["code"].Equals(existing.Values["code"],StringComparison.OrdinalIgnoreCase) || d.Kind == "warehouses" && !values["branchCode"].Equals(existing.Values["branchCode"],StringComparison.OrdinalIgnoreCase))) return Error("لا يمكن تغيير كود السجل أو فرع المخزن.");
        if(existing is not null)values["code"]=existing.Values["code"];
        if(d.Kind=="branches" && (values["code"].Contains(';') || values["code"].Contains(" — ")))return Error("كود الفرع لا يقبل ; أو الفاصل — لأنها تستخدم لربط الفروع.");
        foreach(var f in d.Fields)
        {
            var value = values[f.Key];
            if(value == "[مسح]") { if(f.Required || f.Type == "boolean") return Error("لا يمكن مسح الحقل: " + f.Label); value = ""; }
            else if(!f.Required && value.Length == 0) value = existing?.Values.GetValueOrDefault(f.Key, "") ?? (f.Key == "isActive" ? "true" : f.Type == "boolean" ? "false" : "");
            if(f.Type == "boolean") { value = value.ToLowerInvariant() switch { "نعم" or "true" or "1" => "true", "لا" or "false" or "0" => "false", _ => "INVALID" }; if(value == "INVALID") return Error("اختر نعم أو لا للحقل: " + f.Label); }
            if(f.Required && string.IsNullOrWhiteSpace(value) || value.Length > f.MaxLength) return Error("راجع الحقل وطوله: " + f.Label);
            values[f.Key] = value;
        }
        if(values.TryGetValue("email",out var email) && email.Length>0 && (!MailAddress.TryCreate(email,out var address) || !email.Equals(address.Address,StringComparison.OrdinalIgnoreCase))) return Error("البريد الإلكتروني غير صالح.");
        if(values.GetValueOrDefault("isDefault") == "true" && values["isActive"] != "true") return Error("المخزن الافتراضي يجب أن يكون نشطًا.");
        if(d.Kind=="warehouses"&&existing?.Values.GetValueOrDefault("isDefault")=="true"&&existing.Values["isActive"]=="true"&&(values["isDefault"]!="true"||values["isActive"]!="true"))return Error("اختر مخزنًا افتراضيًا بديلًا قبل تعطيل المخزن الحالي أو إزالة صفته.");
        foreach(var f in d.Fields.Where(f => f.Type is "branch" or "branches" or "coverage"))
        {
            var options = f.Type == "coverage" ? snapshot.Coverage : snapshot.Branches;
            var normalized=new List<string>();
            foreach(var value in values[f.Key].Split(';',StringSplitOptions.RemoveEmptyEntries))
            { var found = options.FirstOrDefault(x => x.Value.Equals(value,StringComparison.OrdinalIgnoreCase)); if(found is null || !found.IsActive && (values["isActive"] == "true" || existing is null || !existing.Values.GetValueOrDefault(f.Key, "").Split(';').Contains(value,StringComparer.OrdinalIgnoreCase))) return Error("قيمة غير موجودة أو غير نشطة في " + f.Label + ": " + value); normalized.Add(found.Value); }
            values[f.Key]=f.Type=="branch"?normalized.FirstOrDefault()??"":Canonical(normalized);
        }
        if(values.GetValueOrDefault("defaultBranchCode", "").Length>0 && !values["branchCodes"].Split(';').Contains(values["defaultBranchCode"],StringComparer.OrdinalIgnoreCase)) return Error("الفرع الافتراضي يجب أن يكون ضمن الفروع المرتبطة.");
        if(d.Kind == "couriers" && existing is not null && !values["branchCode"].Equals(existing.Values["branchCode"],StringComparison.OrdinalIgnoreCase)) return Error("نقل المندوب لفرع آخر غير مسموح حاليًا.");
        if(values.GetValueOrDefault("branchCodes", "").Split(';', StringSplitOptions.RemoveEmptyEntries).Length>100 || values.GetValueOrDefault("coverageCodes", "").Split(';',StringSplitOptions.RemoveEmptyEntries).Length>500) return Error("الحد الأقصى 100 فرع و500 نطاق تغطية للسجل.");
        if(values["isActive"]=="false" && d.Fields.Any(f=>f.Type is "branches" or "coverage" && values[f.Key].Length>0 && (existing is null || values[f.Key]!=existing.Values[f.Key])))return Error("تعديل روابط الفروع أو التغطية يتطلب أن يكون السجل نشطًا.");
        var unchanged = existing is not null && Same(values,existing.Values);
        if(existing is not null && !unchanged && !string.IsNullOrEmpty(input.Version) && input.Version != existing.Version) return Error("السجل تغيّر بعد تنزيل الملف؛ نزّل نسخة حديثة وراجع التعديل.");
        return new(input,values,existing?.Id,existing?.Version,unchanged ? "UNCHANGED" : existing is null ? "NEW" : "UPDATE");
    }
    static string Canonical(IEnumerable<string> values)=>string.Join(';',values.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase));
    public async Task<MasterOutcome> ImportWorkbookAsync(string kind,string token, long company, long actor, CancellationToken ct)
    {
        var plan = protector.Unprotect<MasterPlan>(token);
        if(plan.Rows is null || plan.Rows.Length>2000 || plan.Rows.Any(x=>x is null || x.Input is null) || plan.RequestId==Guid.Empty || plan.Kind!=kind || plan.Company != company || plan.Actor != actor || plan.Expires < DateTimeOffset.UtcNow) throw new ArgumentException("انتهت صلاحية التحقق أو الملف يخص مستخدمًا آخر. أعد التحقق.");
        var results = new List<MasterRowResult>(); var failed = new List<MasterInput>();
        var current=await repository.GetAllMasterDataAsync(kind,company,ct);
        foreach(var row in plan.Rows)
        {
            ct.ThrowIfCancellationRequested();
            var allowed=await AllowedAsync(kind,company,actor,row,current,ct);
            var result = row.Status is "ERROR" or "DUPLICATE" ? new MasterRowResult(row.Input.Row,row.Status,row.Message,row.Id) : !allowed?new MasterRowResult(row.Input.Row,"ERROR","لا توجد صلاحية للإجراء المطلوب على هذا الصف.",row.Id):await repository.SaveMasterDataAsync(plan,row,ct);
            results.Add(result);
            if(result.Status == "ERROR") failed.Add(row.Input with {Error = result.Message});
        }
        return new(results.ToArray(),failed.Count==0 ? null : protector.Protect(new MasterErrorFile(company,actor,plan.Kind,DateTimeOffset.UtcNow.AddHours(2),failed.ToArray())));
    }
    public byte[] DownloadErrors(string kind,string token, long company, long actor)
    {
        var file = protector.Unprotect<MasterErrorFile>(token);
        if(file.Kind!=kind || file.Company!=company || file.Actor!=actor || file.Expires<DateTimeOffset.UtcNow) throw new ArgumentException("انتهت صلاحية ملف الأخطاء.");
        return workbook.Errors(MasterDefinitions.Get(file.Kind),company,file.Rows);
    }
    public async Task<MasterRowResult> SaveManualAsync(string kind,long company,long actor,MasterManualRequest request,CancellationToken ct)
    {
        if(request.RequestId == Guid.Empty || request.Id is <=0 || request.Id.HasValue && string.IsNullOrWhiteSpace(request.Version)) throw new ArgumentException("نسخة السجل ومعرف الطلب مطلوبان للتعديل.");
        var d = MasterDefinitions.Get(kind);
        if(request.Values is null || request.Values.Count>30 || request.Values.Any(x=>x.Value is null || x.Value.Length>31_000)) throw new ArgumentException("بيانات النموذج غير صالحة.");
        var input=new MasterInput(1,request.Values,request.Id,request.Version);
        var previous=await repository.GetPreviousMasterResultAsync(kind,company,actor,request.RequestId,input,ct);
        if(previous is not null)return previous;
        var plan = await BuildPlanAsync(d,company,actor,[new(1,request.Values,request.Id,request.Version)],request.RequestId,ct);
        var row=plan.Rows[0];
        if(row.Status=="ERROR") return new(1,"ERROR",row.Message);
        if(request.Id is null && row.Id.HasValue && row.Status!="UNCHANGED") return new(1,"ERROR","الكود موجود بالفعل؛ افتح السجل لتعديله.");
        if(!await AllowedAsync(kind,company,actor,row,await repository.GetAllMasterDataAsync(kind,company,ct),ct))throw new UnauthorizedAccessException("Missing master action permission");
        return await repository.SaveMasterDataAsync(plan,row,ct);
    }
    async Task<bool> AllowedAsync(string kind,long company,long actor,MasterPlannedRow row,MasterSnapshot snapshot,CancellationToken ct){
        if(row.Status is "ERROR" or "DUPLICATE" or "UNCHANGED")return true;
        var prefix=LogisticsERP.Application.Security.ScreenActions.Master(kind);var old=row.Id.HasValue?snapshot.Records.FirstOrDefault(r=>r.Id==row.Id):null;
        var required=new HashSet<string>();
        if(old is null)required.Add(prefix+"_CREATE");
        else foreach(var entry in row.Values){if(old.Values.GetValueOrDefault(entry.Key,"")==entry.Value)continue;required.Add(prefix+(entry.Key=="isActive"?"_ACTIVATE":entry.Key is "branchCodes" or "defaultBranchCode"?"_BRANCHES":entry.Key=="coverageCodes"?"_COVERAGE":"_UPDATE"));}
        foreach(var code in required)if(!await auth.HasPermission(actor,company,code,ct))return false;return true;
    }

}
