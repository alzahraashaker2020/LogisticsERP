using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class CoreWarehouseConfiguration:IEntityTypeConfiguration<CoreWarehouse> {
 public void Configure(EntityTypeBuilder<CoreWarehouse> b) {
  b.ToTable("Warehouse","core",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.WarehouseID);
  b.Property(e=>e.WarehouseID).HasColumnName("WarehouseID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.WarehouseCode).HasColumnName("WarehouseCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Name).HasColumnName("Name").HasColumnType("nvarchar(200)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsDefault).HasColumnName("IsDefault").HasColumnType("bit").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").HasSentinel(true).IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

