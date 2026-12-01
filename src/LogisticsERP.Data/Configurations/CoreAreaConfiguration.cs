using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class CoreAreaConfiguration:IEntityTypeConfiguration<CoreArea> {
 public void Configure(EntityTypeBuilder<CoreArea> b) {
  b.ToTable("Area","core",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AreaID);
  b.Property(e=>e.AreaID).HasColumnName("AreaID").HasColumnType("int").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.GovernorateID).HasColumnName("GovernorateID").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Code).HasColumnName("Code").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.NameEn).HasColumnName("NameEn").HasColumnType("nvarchar(150)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.NameAr).HasColumnName("NameAr").HasColumnType("nvarchar(150)").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

