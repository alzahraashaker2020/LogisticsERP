using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsShipmentPriceOverrideConfiguration:IEntityTypeConfiguration<OpsShipmentPriceOverride> {
 public void Configure(EntityTypeBuilder<OpsShipmentPriceOverride> b) {
  b.ToTable("ShipmentPriceOverride","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ShipmentPriceOverrideID);
  b.Property(e=>e.ShipmentPriceOverrideID).HasColumnName("ShipmentPriceOverrideID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.OldFee).HasColumnName("OldFee").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.NewFee).HasColumnName("NewFee").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReasonCode).HasColumnName("ReasonCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReasonNotes).HasColumnName("ReasonNotes").HasColumnType("nvarchar(1000)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ApprovalStatus).HasColumnName("ApprovalStatus").HasColumnType("nvarchar(20)").HasDefaultValueSql("(N'PENDING')").IsRequired();
  b.Property(e=>e.RequestedByUserID).HasColumnName("RequestedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ApprovedByUserID).HasColumnName("ApprovedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.RequestedAt).HasColumnName("RequestedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ApprovedAt).HasColumnName("ApprovedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

