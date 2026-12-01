using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinCashReconciliationResolutionConfiguration:IEntityTypeConfiguration<FinCashReconciliationResolution> {
 public void Configure(EntityTypeBuilder<FinCashReconciliationResolution> b) {
  b.ToTable("CashReconciliationResolution","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CashReconciliationResolutionID);
  b.Property(e=>e.CashReconciliationResolutionID).HasColumnName("CashReconciliationResolutionID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CashReconciliationID).HasColumnName("CashReconciliationID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ResolutionType).HasColumnName("ResolutionType").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CashHandoverID).HasColumnName("CashHandoverID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AdjustmentID).HasColumnName("AdjustmentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.SettlementID).HasColumnName("SettlementID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(20)").HasDefaultValueSql("(N'PENDING')").IsRequired();
  b.Property(e=>e.ApprovedByUserID).HasColumnName("ApprovedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.PostedAt).HasColumnName("PostedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

