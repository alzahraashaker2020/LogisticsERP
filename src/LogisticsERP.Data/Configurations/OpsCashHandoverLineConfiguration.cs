using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsCashHandoverLineConfiguration:IEntityTypeConfiguration<OpsCashHandoverLine> {
 public void Configure(EntityTypeBuilder<OpsCashHandoverLine> b) {
  b.ToTable("CashHandoverLine","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CashHandoverLineID);
  b.Property(e=>e.CashHandoverLineID).HasColumnName("CashHandoverLineID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CashHandoverID).HasColumnName("CashHandoverID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CollectionID).HasColumnName("CollectionID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AllocatedAmount).HasColumnName("AllocatedAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
 }
}

