using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsManifestShipmentConfiguration:IEntityTypeConfiguration<OpsManifestShipment> {
 public void Configure(EntityTypeBuilder<OpsManifestShipment> b) {
  b.ToTable("ManifestShipment","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>new{e.ManifestID,e.ShipmentID});
  b.Property(e=>e.ManifestID).HasColumnName("ManifestID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignmentID).HasColumnName("AssignmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
 }
}

