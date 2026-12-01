using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinLedgerEntryConfiguration:IEntityTypeConfiguration<FinLedgerEntry> {
 public void Configure(EntityTypeBuilder<FinLedgerEntry> b) {
  b.ToTable("LedgerEntry","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.LedgerEntryID);
  b.Property(e=>e.LedgerEntryID).HasColumnName("LedgerEntryID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.FinancialAccountID).HasColumnName("FinancialAccountID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.FinancialSnapshotID).HasColumnName("FinancialSnapshotID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.EntryTypeCode).HasColumnName("EntryTypeCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.DebitAmount).HasColumnName("DebitAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.CreditAmount).HasColumnName("CreditAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.ReferenceType).HasColumnName("ReferenceType").HasColumnType("nvarchar(40)").ValueGeneratedNever();
  b.Property(e=>e.ReferenceID).HasColumnName("ReferenceID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.PostedAt).HasColumnName("PostedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.PostedByUserID).HasColumnName("PostedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsReversed).HasColumnName("IsReversed").HasColumnType("bit").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.ReversalOfLedgerEntryID).HasColumnName("ReversalOfLedgerEntryID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.SourceEventCode).HasColumnName("SourceEventCode").HasColumnType("nvarchar(80)").ValueGeneratedNever();
  b.Property(e=>e.SourceEventID).HasColumnName("SourceEventID").HasColumnType("bigint").ValueGeneratedNever();
 }
}

