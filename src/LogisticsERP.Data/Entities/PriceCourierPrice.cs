namespace LogisticsERP.Data.Entities;
public sealed class PriceCourierPrice {
 public long CourierPriceID {get;set;}
 public long CompanyID {get;set;}
 public int GovernorateID {get;set;}
 public int AreaID {get;set;}
 public decimal CourierFee {get;set;}
 public DateTime EffectiveFrom {get;set;}
 public DateTime? EffectiveTo {get;set;}
 public int VersionNo {get;set;}
 public bool IsActive {get;set;}
 public byte[] RowVersion {get;set;} = null!;
}

