using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinSettlementConfiguration:IEntityTypeConfiguration<FinSettlement> {
 public void Configure(EntityTypeBuilder<FinSettlement> b) {
  b.ToTable("Settlement","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.SettlementID);
  b.Property(e=>e.SettlementID).HasColumnName("SettlementID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.FinancialAccountID).HasColumnName("FinancialAccountID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.SettlementNo).HasColumnName("SettlementNo").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PeriodFrom).HasColumnName("PeriodFrom").HasColumnType("date").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PeriodTo).HasColumnName("PeriodTo").HasColumnType("date").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.GrossAmount).HasColumnName("GrossAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AdjustmentAmount).HasColumnName("AdjustmentAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.NetAmount).HasColumnName("NetAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ApprovedByUserID).HasColumnName("ApprovedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.ApprovedAt).HasColumnName("ApprovedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

