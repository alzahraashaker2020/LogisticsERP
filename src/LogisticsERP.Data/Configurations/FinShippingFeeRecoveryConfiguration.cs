using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinShippingFeeRecoveryConfiguration:IEntityTypeConfiguration<FinShippingFeeRecovery> {
 public void Configure(EntityTypeBuilder<FinShippingFeeRecovery> b) {
  b.ToTable("ShippingFeeRecovery","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ShippingFeeRecoveryID);
  b.Property(e=>e.ShippingFeeRecoveryID).HasColumnName("ShippingFeeRecoveryID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FinancialSnapshotID).HasColumnName("FinancialSnapshotID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FeeDue).HasColumnName("FeeDue").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FeeReserved).HasColumnName("FeeReserved").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.FeeRecovered).HasColumnName("FeeRecovered").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

