using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class RefShipmentStatusConfiguration:IEntityTypeConfiguration<RefShipmentStatus> {
 public void Configure(EntityTypeBuilder<RefShipmentStatus> b) {
  b.ToTable("ShipmentStatus","ref",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.StatusCode);
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.StatusName).HasColumnName("StatusName").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.SortOrder).HasColumnName("SortOrder").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsTerminal).HasColumnName("IsTerminal").HasColumnType("bit").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

