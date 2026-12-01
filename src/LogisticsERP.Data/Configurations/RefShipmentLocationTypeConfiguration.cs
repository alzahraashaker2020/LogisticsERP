using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class RefShipmentLocationTypeConfiguration:IEntityTypeConfiguration<RefShipmentLocationType> {
 public void Configure(EntityTypeBuilder<RefShipmentLocationType> b) {
  b.ToTable("ShipmentLocationType","ref",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.LocationTypeCode);
  b.Property(e=>e.LocationTypeCode).HasColumnName("LocationTypeCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.LocationTypeName).HasColumnName("LocationTypeName").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

