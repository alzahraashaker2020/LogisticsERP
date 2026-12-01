using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class CoreGovernorateConfiguration:IEntityTypeConfiguration<CoreGovernorate> {
 public void Configure(EntityTypeBuilder<CoreGovernorate> b) {
  b.ToTable("Governorate","core",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.GovernorateID);
  b.Property(e=>e.GovernorateID).HasColumnName("GovernorateID").HasColumnType("int").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.Code).HasColumnName("Code").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.NameEn).HasColumnName("NameEn").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.NameAr).HasColumnName("NameAr").HasColumnType("nvarchar(100)").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

