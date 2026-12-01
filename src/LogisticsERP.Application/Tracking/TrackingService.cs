namespace LogisticsERP.Application.Tracking;
public sealed record ShipmentDocument(long Id,string TrackingNo,string Company,string Branch,string Merchant,string CustomerName,string CustomerMobile,string CustomerAddress,decimal OrderAmount,int ItemCount,string? Description,string Status,string? OrderNo,decimal ShippingFee=0,LogisticsERP.Application.Tenancy.BrandingView? Branding=null);
public sealed record LocationRequest([property:System.Text.Json.Serialization.JsonRequired] double Latitude,[property:System.Text.Json.Serialization.JsonRequired] double Longitude,[property:System.Text.Json.Serialization.JsonRequired] double Accuracy,[property:System.Text.Json.Serialization.JsonRequired] DateTimeOffset CapturedAt);
public sealed record LocationView(long CourierId,string CourierName,double Latitude,double Longitude,double Accuracy,DateTimeOffset CapturedAt,bool Fresh);
public sealed record TrackingEvent(string Status,DateTimeOffset At);
public sealed record ShipmentTracking(long Id,string TrackingNo,string Status,TrackingEvent[] Events,LocationView? Location);
public interface ITrackingRepository {
 Task<ShipmentDocument[]> GetShipmentDocumentsAsync(long company,long actor,string[] tracking,CancellationToken ct);
 Task<ShipmentTracking?> GetShipmentTrackingAsync(long company,long actor,long id,CancellationToken ct);
 Task SaveCourierLocationAsync(long company,long actor,Guid session,LocationRequest? point,CancellationToken ct);
 Task<LocationView[]> GetCourierLocationsAsync(long company,long actor,CancellationToken ct);
}
public sealed class TrackingService(ITrackingRepository repository,LogisticsERP.Application.Tenancy.TenantService tenants){
 public Task<ShipmentDocument[]> GetShipmentDocumentsAsync(long company,long actor,string[] tracking,CancellationToken ct){if(tracking is null||tracking.Length is <1 or >100||tracking.Any(t=>string.IsNullOrWhiteSpace(t)||t.Length>80)||tracking.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=tracking.Length)throw new ArgumentException("اختر من 1 إلى 100 رقم شحنة مختلف.");return Documents(company,actor,tracking.Select(t=>t.Trim()).ToArray(),ct);}
 async Task<ShipmentDocument[]> Documents(long company,long actor,string[] tracking,CancellationToken ct){var rows=await repository.GetShipmentDocumentsAsync(company,actor,tracking,ct);var brand=await tenants.GetBrandingAsync(company,ct);return rows.Select(r=>r with{Branding=brand}).ToArray();}
 public Task<ShipmentTracking?> GetShipmentTrackingAsync(long c,long u,long id,CancellationToken ct)=>repository.GetShipmentTrackingAsync(c,u,id,ct);
 public Task<LocationView[]> GetCourierLocationsAsync(long c,long u,CancellationToken ct)=>repository.GetCourierLocationsAsync(c,u,ct);
 public Task SaveCourierLocationAsync(long c,long u,Guid session,LocationRequest? p,CancellationToken ct){if(p is not null&&(!double.IsFinite(p.Latitude)||!double.IsFinite(p.Longitude)||!double.IsFinite(p.Accuracy)||p.Latitude is <-90 or >90||p.Longitude is <-180 or >180||p.Accuracy is <0 or >1000||p.CapturedAt<DateTimeOffset.UtcNow.AddMinutes(-2)||p.CapturedAt>DateTimeOffset.UtcNow.AddSeconds(30)))throw new ArgumentException("الموقع غير صالح أو قديم أو دقته غير كافية؛ حاول من مكان أوضح.");return repository.SaveCourierLocationAsync(c,u,session,p,ct);}
}



