using System.Security.Cryptography;
using System.Text.Json;
namespace LogisticsERP.Application.MasterData;

public sealed record MasterField(string Key, string Label, int MaxLength = 200, bool Required = false, string Type = "text");
public sealed record MasterDefinition(string Kind, string Label, string ReadPermission, string ManagePermission, MasterField[] Fields);
public static class MasterDefinitions
{
    static MasterField Code = new("code", "الكود", 30, true), Name = new("name", "الاسم", 200, true), Active = new("isActive", "نشط", 5, false, "boolean");
    static MasterField Branch = new("branchCode", "الفرع", 300, true, "branch"), Mobile = new("mobile", "الهاتف", 30), Email = new("email", "البريد الإلكتروني", 254), Address = new("address", "العنوان", 500);
    static MasterField Branches = new("branchCodes", "الفروع المرتبطة", 3100, false, "branches"), Coverage = new("coverageCodes", "التغطية", 31_000, false, "coverage");
    public static readonly MasterDefinition[] All = [
        new("branches", "الفروع", "CORE_BRANCHES_READ", "CORE_BRANCHES_MANAGE", [Code, Name, Address, Active]),
        new("warehouses", "المخازن", "CORE_WAREHOUSES_READ", "CORE_WAREHOUSES_MANAGE", [Code, Name, Branch, new("isDefault", "مخزن افتراضي", 5, false, "boolean"), Active]),
        new("merchants", "التجار", "PARTY_MERCHANTS_READ", "PARTY_MERCHANTS_MANAGE", [Code, Name, Mobile, Email, Address, Branches, new("defaultBranchCode", "الفرع الافتراضي", 300, false, "branch"), Active]),
        new("couriers", "المندوبون", "PARTY_COURIERS_READ", "PARTY_COURIERS_MANAGE", [Code, Name, Branch, Mobile, new("nationalId", "الرقم القومي", 30), Coverage, Active]),
        new("agents", "الوكلاء", "PARTY_AGENTS_READ", "PARTY_AGENTS_MANAGE", [Code, Name, Mobile, Email, new("commercialRegistrationNo", "السجل التجاري", 50), new("taxNo", "الرقم الضريبي", 50), Branches, Coverage, Active])
    ];
    public static MasterDefinition Get(string kind) => All.Single(x => x.Kind == kind);
    public static string Version(MasterRecord row) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { row.Id, Values = row.Values.OrderBy(x => x.Key).ToArray() })));
    public static string Key(MasterDefinition d, Dictionary<string,string> v) => JsonSerializer.Serialize(d.Kind=="warehouses" ? new[]{v.GetValueOrDefault("branchCode", ""),v.GetValueOrDefault("code", "")} : new[]{v.GetValueOrDefault("code", "")});
}
public sealed record MasterRecord(long Id, Dictionary<string,string> Values, string Version = "");
public sealed record MasterOption(string Value, string Label, bool IsActive);
public sealed record MasterSnapshot(MasterRecord[] Records, MasterOption[] Branches, MasterOption[] Coverage, Dictionary<string,MasterOption[]>? Options=null);
public sealed record MasterInput(int Row, Dictionary<string,string> Values, long? Id = null, string? Version = null, string? Error = null);
public sealed record MasterPlannedRow(MasterInput Input, Dictionary<string,string> Values, long? Id, string? Version, string Status, string? Message = null);
public sealed record MasterPlan(long Company, long Actor, string Kind, Guid RequestId, DateTimeOffset Expires, MasterPlannedRow[] Rows);
public sealed record MasterPreview(string Token, MasterPlannedRow[] Rows);
public sealed record MasterRowResult(int Row, string Status, string? Message = null, long? Id = null);
public sealed record MasterOutcome(MasterRowResult[] Rows, string? ErrorsToken);
public sealed record MasterErrorFile(long Company, long Actor, string Kind, DateTimeOffset Expires, MasterInput[] Rows);
public sealed record MasterManualRequest(Dictionary<string,string> Values, Guid RequestId, long? Id = null, string? Version = null);
public interface IMasterRepository
{
    Task<MasterSnapshot> GetAllMasterDataAsync(string kind, long company, CancellationToken ct);
    Task<MasterRowResult> SaveMasterDataAsync(MasterPlan plan, MasterPlannedRow row, CancellationToken ct);
    Task<MasterRowResult?> GetPreviousMasterResultAsync(string kind,long company,long actor,Guid requestId,MasterInput input,CancellationToken ct);
}
public interface IMasterWorkbook
{
    byte[] Template(MasterDefinition definition, long company, MasterSnapshot snapshot);
    MasterInput[] Read(MasterDefinition definition, long company, byte[] bytes);
    byte[] Errors(MasterDefinition definition, long company, MasterInput[] rows);
}
public interface IMasterTokenProtector { string Protect<T>(T value); T Unprotect<T>(string token); }
