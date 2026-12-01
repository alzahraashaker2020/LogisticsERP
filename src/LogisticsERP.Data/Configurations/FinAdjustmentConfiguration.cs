using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinAdjustmentConfiguration:IEntityTypeConfiguration<FinAdjustment> {
 public void Configure(EntityTypeBuilder<FinAdjustment> b) {
  b.ToTable("Adjustment","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AdjustmentID);
  b.Property(e=>e.AdjustmentID).HasColumnName("AdjustmentID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.FinancialAccountID).HasColumnName("FinancialAccountID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.SettlementID).HasColumnName("SettlementID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AdjustmentTypeCode).HasColumnName("AdjustmentTypeCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Reason).HasColumnName("Reason").HasColumnType("nvarchar(1000)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ApprovedByUserID).HasColumnName("ApprovedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ApprovedAt).HasColumnName("ApprovedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.ReversalOfAdjustmentID).HasColumnName("ReversalOfAdjustmentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.SourceEventCode).HasColumnName("SourceEventCode").HasColumnType("nvarchar(80)").ValueGeneratedNever();
  b.Property(e=>e.SourceEventID).HasColumnName("SourceEventID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.PostedAt).HasColumnName("PostedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.ReasonCode).HasColumnName("ReasonCode").HasColumnType("nvarchar(50)").ValueGeneratedNever();
 }
}

