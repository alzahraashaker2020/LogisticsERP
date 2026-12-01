using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinApiCustomerRefundRecoveryConfiguration:IEntityTypeConfiguration<FinApiCustomerRefundRecovery> {
 public void Configure(EntityTypeBuilder<FinApiCustomerRefundRecovery> b) {
  b.ToTable("ApiCustomerRefundRecovery","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CustomerRefundID);
  b.Property(e=>e.CustomerRefundID).HasColumnName("CustomerRefundID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FinancialAccountID).HasColumnName("FinancialAccountID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CoveredAmount).HasColumnName("CoveredAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.ReservedAmount).HasColumnName("ReservedAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.RecoveredAmount).HasColumnName("RecoveredAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
 }
}

