namespace LogisticsERP.Application.Sorting;
public static class SortingRules {
 public static string? ValidateBatch(SortingRequest r)=>r.WarehouseId<=0||r.Items is null||r.Items.Length is <1 or >100||r.Items.Any(i=>i is null||i.ShipmentId<=0)||r.Items.Select(i=>i.ShipmentId).Distinct().Count()!=r.Items.Length?"Specify 1 to 100 distinct shipments with their current ETags":null;
}

