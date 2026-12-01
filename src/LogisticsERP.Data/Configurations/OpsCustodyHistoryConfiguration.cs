using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsCustodyHistoryConfiguration:IEntityTypeConfiguration<OpsCustodyHistory> {
 public void Configure(EntityTypeBuilder<OpsCustodyHistory> b) {
  b.ToTable("CustodyHistory","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CustodyHistoryID);
  b.Property(e=>e.CustodyHistoryID).HasColumnName("CustodyHistoryID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignmentID).HasColumnName("AssignmentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.HolderType).HasColumnName("HolderType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.WarehouseID).HasColumnName("WarehouseID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.FromAt).HasColumnName("FromAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ToAt).HasColumnName("ToAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.ConfirmedByUserID).HasColumnName("ConfirmedByUserID").HasColumnType("bigint").ValueGeneratedNever();
 }
}

