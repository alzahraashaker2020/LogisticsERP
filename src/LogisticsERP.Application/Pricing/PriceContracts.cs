using System.Text.Json;
using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Pricing;
public enum PriceKind { Merchant, Agent, Courier }
public sealed record PriceRequest([property: JsonRequired] int GovernorateId,[property: JsonRequired] int AreaId,[property: JsonRequired] decimal Fee,[property: JsonRequired, JsonConverter(typeof(PriceInstantConverter))] DateTimeOffset EffectiveFrom,[property: JsonConverter(typeof(PriceInstantConverter))] DateTimeOffset? EffectiveTo=null,long? ReplacePriceId=null,string? ReplaceETag=null);
public sealed record PriceCloseRequest([property: JsonRequired, JsonConverter(typeof(PriceInstantConverter))] DateTimeOffset EffectiveTo);
public sealed record PriceInfo(long Id,long OwnerId,int GovernorateId,int AreaId,decimal Fee,[property: JsonRequired, JsonConverter(typeof(PriceInstantConverter))] DateTimeOffset EffectiveFrom,DateTimeOffset? EffectiveTo,int VersionNo,bool IsActive,string RowVersion);
public sealed record PriceResult(int Status,object? Value=null,string? Error=null,string? Tag=null);
public interface IPricingRepository {
 Task<PriceResult> GetPricingAsync(PriceKind kind,long company,long owner,long? id,int page,int size,int? area,DateTimeOffset? at,CancellationToken ct);
 Task<PriceResult> CreatePricingAsync(PriceKind kind,long company,long actor,long owner,PriceRequest request,CancellationToken ct);
 Task<PriceResult> ClosePricingAsync(PriceKind kind,long company,long actor,long owner,long id,PriceCloseRequest request,string? tag,CancellationToken ct);
}
public sealed class PriceInstantConverter:JsonConverter<DateTimeOffset> {
 public override DateTimeOffset Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options){var text=reader.GetString();if(text is null||!System.Text.RegularExpressions.Regex.IsMatch(text,@"(?:Z|[+-]\d{2}:\d{2})$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)||!DateTimeOffset.TryParse(text,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var value))throw new JsonException("Pricing timestamps require an explicit offset or Z");return value;}
 public override void Write(Utf8JsonWriter writer,DateTimeOffset value,JsonSerializerOptions options)=>writer.WriteStringValue(value);
}



