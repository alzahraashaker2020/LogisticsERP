using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsSortingBatchShipmentConfiguration:IEntityTypeConfiguration<OpsSortingBatchShipment> {
 public void Configure(EntityTypeBuilder<OpsSortingBatchShipment> b) {
  b.ToTable("SortingBatchShipment","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>new{e.SortingBatchID,e.ShipmentID});
  b.Property(e=>e.SortingBatchID).HasColumnName("SortingBatchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AddedAt).HasColumnName("AddedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

