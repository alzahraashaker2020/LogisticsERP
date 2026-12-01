using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsShipmentStatusHistoryConfiguration:IEntityTypeConfiguration<OpsShipmentStatusHistory> {
 public void Configure(EntityTypeBuilder<OpsShipmentStatusHistory> b) {
  b.ToTable("ShipmentStatusHistory","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ShipmentStatusHistoryID);
  b.Property(e=>e.ShipmentStatusHistoryID).HasColumnName("ShipmentStatusHistoryID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FromStatusCode).HasColumnName("FromStatusCode").HasColumnType("nvarchar(40)").ValueGeneratedNever();
  b.Property(e=>e.ToStatusCode).HasColumnName("ToStatusCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ChangedByUserID).HasColumnName("ChangedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.Notes).HasColumnName("Notes").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
  b.Property(e=>e.ChangedAt).HasColumnName("ChangedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

