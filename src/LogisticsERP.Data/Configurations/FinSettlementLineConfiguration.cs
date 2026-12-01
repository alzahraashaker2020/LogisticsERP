using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinSettlementLineConfiguration:IEntityTypeConfiguration<FinSettlementLine> {
 public void Configure(EntityTypeBuilder<FinSettlementLine> b) {
  b.ToTable("SettlementLine","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.SettlementLineID);
  b.Property(e=>e.SettlementLineID).HasColumnName("SettlementLineID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.SettlementID).HasColumnName("SettlementID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.LedgerEntryID).HasColumnName("LedgerEntryID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.LineTypeCode).HasColumnName("LineTypeCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
 }
}

