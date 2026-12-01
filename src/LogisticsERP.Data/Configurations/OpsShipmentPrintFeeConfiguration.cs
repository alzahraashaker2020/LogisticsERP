using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsShipmentPrintFeeConfiguration:IEntityTypeConfiguration<OpsShipmentPrintFee>{public void Configure(EntityTypeBuilder<OpsShipmentPrintFee>b){b.HasNoKey();b.ToView("ApiShipmentPrintFee","ops");b.Property(x=>x.ShippingFee).HasPrecision(18,2);}}
