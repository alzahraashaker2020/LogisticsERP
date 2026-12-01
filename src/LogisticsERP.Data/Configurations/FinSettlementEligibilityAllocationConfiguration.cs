using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinSettlementEligibilityAllocationConfiguration:IEntityTypeConfiguration<FinSettlementEligibilityAllocation> {
 public void Configure(EntityTypeBuilder<FinSettlementEligibilityAllocation> b) {
  b.ToTable("SettlementEligibilityAllocation","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.EligibilityAllocationID);
  b.Property(e=>e.EligibilityAllocationID).HasColumnName("EligibilityAllocationID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CollectionID).HasColumnName("CollectionID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CashHandoverLineID).HasColumnName("CashHandoverLineID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FinancialAccountID).HasColumnName("FinancialAccountID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EligibleAmount).HasColumnName("EligibleAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReservedAmount).HasColumnName("ReservedAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.SettledAmount).HasColumnName("SettledAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

