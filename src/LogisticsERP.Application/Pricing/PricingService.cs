using System.Text.Json;
using System.Text.Json.Serialization;
namespace LogisticsERP.Application.Pricing;
public interface IPricingService {
 Task<PriceResult> GetPricingAsync(PriceKind kind,long company,long owner,long? id,int page,int size,int? area,DateTimeOffset? at,CancellationToken ct);
 Task<PriceResult> CreatePricingAsync(PriceKind kind,long company,long actor,long owner,PriceRequest request,CancellationToken ct);
 Task<PriceResult> ClosePricingAsync(PriceKind kind,long company,long actor,long owner,long id,PriceCloseRequest request,string? tag,CancellationToken ct);
}
public sealed class PricingService(IPricingRepository repository,LogisticsERP.Application.Security.AuthService auth):IPricingService {
 public Task<PriceResult> GetPricingAsync(PriceKind kind,long company,long owner,long? id,int page,int size,int? area,DateTimeOffset? at,CancellationToken ct)=>repository.GetPricingAsync(kind,company,owner,id,page,size,area,at,ct);
 public async Task<PriceResult> CreatePricingAsync(PriceKind kind,long company,long actor,long owner,PriceRequest request,CancellationToken ct){var prefix="PRICE_"+(kind==PriceKind.Merchant?"MERCHANTS":kind==PriceKind.Agent?"AGENTS":"COURIERS");if(request.ReplacePriceId.HasValue&&!await auth.HasPermission(actor,company,prefix+"_CLOSE",ct))return new(403,Error:"Missing permission to close the replaced price");return await repository.CreatePricingAsync(kind,company,actor,owner,request,ct);}
 public Task<PriceResult> ClosePricingAsync(PriceKind kind,long company,long actor,long owner,long id,PriceCloseRequest request,string? tag,CancellationToken ct)=>repository.ClosePricingAsync(kind,company,actor,owner,id,request,tag,ct);
}


