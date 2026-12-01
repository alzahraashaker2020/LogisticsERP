using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsReturnRequestConfiguration:IEntityTypeConfiguration<OpsReturnRequest> {
 public void Configure(EntityTypeBuilder<OpsReturnRequest> b) {
  b.ToTable("ReturnRequest","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ReturnRequestID);
  b.Property(e=>e.ReturnRequestID).HasColumnName("ReturnRequestID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestedByUserID).HasColumnName("RequestedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReasonCode).HasColumnName("ReasonCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReasonNotes).HasColumnName("ReasonNotes").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestedAt).HasColumnName("RequestedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ReviewedByUserID).HasColumnName("ReviewedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.ReviewedAt).HasColumnName("ReviewedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
 }
}

