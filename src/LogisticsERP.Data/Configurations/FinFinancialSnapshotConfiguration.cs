using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinFinancialSnapshotConfiguration:IEntityTypeConfiguration<FinFinancialSnapshot> {
 public void Configure(EntityTypeBuilder<FinFinancialSnapshot> b) {
  b.ToTable("FinancialSnapshot","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.FinancialSnapshotID);
  b.Property(e=>e.FinancialSnapshotID).HasColumnName("FinancialSnapshotID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.MerchantPriceID).HasColumnName("MerchantPriceID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CourierPriceID).HasColumnName("CourierPriceID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentPriceID).HasColumnName("AgentPriceID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.OriginalShippingFee).HasColumnName("OriginalShippingFee").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AppliedShippingFee).HasColumnName("AppliedShippingFee").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsPriceOverridden).HasColumnName("IsPriceOverridden").HasColumnType("bit").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.OverrideReason).HasColumnName("OverrideReason").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
  b.Property(e=>e.OrderAmount).HasColumnName("OrderAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CollectedAmount).HasColumnName("CollectedAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.DifferenceAmount).HasColumnName("DifferenceAmount").HasColumnType("decimal(19,2)").HasComputedColumnSql("([OrderAmount]-[CollectedAmount])");
  b.Property(e=>e.CourierCost).HasColumnName("CourierCost").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.AgentCost).HasColumnName("AgentCost").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.PolicyVersion).HasColumnName("PolicyVersion").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ApprovedByUserID).HasColumnName("ApprovedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.ApprovedAt).HasColumnName("ApprovedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
 }
}

