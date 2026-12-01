using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsCashHandoverShippingFeeLineConfiguration:IEntityTypeConfiguration<OpsCashHandoverShippingFeeLine> {
 public void Configure(EntityTypeBuilder<OpsCashHandoverShippingFeeLine> b) {
  b.ToTable("CashHandoverShippingFeeLine","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CashHandoverShippingFeeLineID);
  b.Property(e=>e.CashHandoverShippingFeeLineID).HasColumnName("CashHandoverShippingFeeLineID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CashHandoverID).HasColumnName("CashHandoverID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShippingFeeCollectionID).HasColumnName("ShippingFeeCollectionID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AllocatedAmount).HasColumnName("AllocatedAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
 }
}

