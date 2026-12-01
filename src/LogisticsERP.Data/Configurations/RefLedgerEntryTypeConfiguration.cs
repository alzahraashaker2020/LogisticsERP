using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class RefLedgerEntryTypeConfiguration:IEntityTypeConfiguration<RefLedgerEntryType> {
 public void Configure(EntityTypeBuilder<RefLedgerEntryType> b) {
  b.ToTable("LedgerEntryType","ref",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.EntryTypeCode);
  b.Property(e=>e.EntryTypeCode).HasColumnName("EntryTypeCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EntryTypeName).HasColumnName("EntryTypeName").HasColumnType("nvarchar(150)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

