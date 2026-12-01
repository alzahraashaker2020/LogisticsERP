using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinPaymentAllocationConfiguration:IEntityTypeConfiguration<FinPaymentAllocation> {
 public void Configure(EntityTypeBuilder<FinPaymentAllocation> b) {
  b.ToTable("PaymentAllocation","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.PaymentAllocationID);
  b.Property(e=>e.PaymentAllocationID).HasColumnName("PaymentAllocationID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.PaymentID).HasColumnName("PaymentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.SettlementID).HasColumnName("SettlementID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReversalOfPaymentAllocationID).HasColumnName("ReversalOfPaymentAllocationID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AllocatedAt).HasColumnName("AllocatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

