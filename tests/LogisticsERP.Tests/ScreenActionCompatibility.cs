using LogisticsERP.Application.Security;
namespace LogisticsERP.Tests;
public sealed partial class AdvancedAuthIntegrationTests{
 static string[] CompatiblePermissions(string[] codes){var result=ScreenActions.Expand(codes).ToHashSet();
 if(codes.Any(c=>new[]{"OPS_SHIPMENTS_CREATE"}.Contains(c))){result.Add("OPS_SHIPMENTS_IMPORT");result.Add("OPS_SHIPMENTS_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_SHIPMENTS_RECEIVE"}.Contains(c))){result.Add("OPS_RECEIVING_IMPORT");result.Add("OPS_RECEIVING_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_SORTING_READ","OPS_SORTING_CREATE"}.Contains(c))){result.Add("OPS_SORTING_IMPORT");result.Add("OPS_SORTING_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_ASSIGNMENTS_READ","OPS_ASSIGNMENTS_CREATE"}.Contains(c))){result.Add("OPS_ASSIGNMENTS_IMPORT");result.Add("OPS_ASSIGNMENTS_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_DELIVERY_READ","OPS_DELIVERY_DISPATCH","OPS_DELIVERY_ATTEMPTS_CREATE","OPS_ASSIGNMENTS_CONFIRM"}.Contains(c))){result.Add("OPS_DELIVERY_IMPORT");result.Add("OPS_DELIVERY_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_COLLECTIONS_READ","OPS_COLLECTIONS_CREATE"}.Contains(c))){result.Add("OPS_COLLECTIONS_IMPORT");result.Add("OPS_COLLECTIONS_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_SHIPPING_FEES_READ","OPS_SHIPPING_FEES_COLLECT"}.Contains(c))){result.Add("OPS_SHIPPING_FEES_IMPORT");result.Add("OPS_SHIPPING_FEES_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_CASH_HANDOVERS_READ"}.Contains(c))){result.Add("OPS_CASH_HANDOVERS_IMPORT");result.Add("OPS_CASH_HANDOVERS_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_RETURNS_READ"}.Contains(c))){result.Add("OPS_RETURNS_IMPORT");result.Add("OPS_RETURNS_EXPORT");}
 if(codes.Any(c=>new[]{"OPS_POST_RETURNS_READ"}.Contains(c))){result.Add("OPS_POST_RETURNS_IMPORT");result.Add("OPS_POST_RETURNS_EXPORT");}
 if(codes.Any(c=>new[]{"FIN_SETTLEMENTS_READ"}.Contains(c))){result.Add("FIN_SETTLEMENTS_IMPORT");result.Add("FIN_SETTLEMENTS_EXPORT");}
 if(codes.Any(c=>new[]{"FIN_PAYMENTS_READ"}.Contains(c))){result.Add("FIN_PAYMENTS_IMPORT");result.Add("FIN_PAYMENTS_EXPORT");}
 if(codes.Contains("CORE_GEOGRAPHY_READ"))result.Add("CORE_GEOGRAPHY_EXPORT");return result.ToArray();
 }}
