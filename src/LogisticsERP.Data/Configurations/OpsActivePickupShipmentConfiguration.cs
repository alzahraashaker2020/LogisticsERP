using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsActivePickupShipmentConfiguration:IEntityTypeConfiguration<OpsActivePickupShipment>{public void Configure(EntityTypeBuilder<OpsActivePickupShipment>b){b.HasNoKey();b.ToView("ApiActivePickupShipment","ops");}}
