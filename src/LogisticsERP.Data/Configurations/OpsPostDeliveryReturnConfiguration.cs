using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsPostDeliveryReturnConfiguration:IEntityTypeConfiguration<OpsPostDeliveryReturn> {
 public void Configure(EntityTypeBuilder<OpsPostDeliveryReturn> b) {
  b.ToTable("PostDeliveryReturn","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.PostDeliveryReturnID);
  b.Property(e=>e.PostDeliveryReturnID).HasColumnName("PostDeliveryReturnID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReasonCode).HasColumnName("ReasonCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReasonNotes).HasColumnName("ReasonNotes").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestedByUserID).HasColumnName("RequestedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ApprovedByUserID).HasColumnName("ApprovedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.RequestedAt).HasColumnName("RequestedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ApprovedAt).HasColumnName("ApprovedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.ClosedAt).HasColumnName("ClosedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

