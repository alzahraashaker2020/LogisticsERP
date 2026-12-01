namespace LogisticsERP.Application.Shipments;
public static class ShipmentRules {
 static bool Required(string? text,int max)=>!string.IsNullOrWhiteSpace(text)&&text.Trim().Length<=max;
 public static string? ValidateCreation(ShipmentRequest r)=>r.MerchantId<=0||r.BranchId<=0||r.GovernorateId<=0||r.AreaId<=0||!Required(r.CustomerName,200)||!Required(r.CustomerMobile,30)||!Required(r.CustomerAddress,500)||(r.MerchantOrderNo?.Length??0)>100||(r.ShipmentDescription?.Length??0)>500||r.ItemCount<=0||r.OrderAmount<0||r.OrderAmount>9999999999999999.99m||decimal.Round(r.OrderAmount,2)!=r.OrderAmount?"Invalid shipment fields":null;
 public static string? ValidateReceiving(long id,ShipmentReceiveRequest r)=>id<=0||r.WarehouseId<=0||(r.Notes?.Length??0)>1000?"Invalid receiving fields":null;
}

