using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class CoreCompanyConfiguration:IEntityTypeConfiguration<CoreCompany> {
 public void Configure(EntityTypeBuilder<CoreCompany> b) {
  b.Property(e=>e.SaaSVersion).IsRowVersion();
  b.ToTable("Company","core",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CompanyID);
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyCode).HasColumnName("CompanyCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Name).HasColumnName("Name").HasColumnType("nvarchar(200)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.DefaultCurrencyCode).HasColumnName("DefaultCurrencyCode").HasColumnType("char(3)").HasDefaultValueSql("('EGP')").IsRequired();
  b.Property(e=>e.TimeZoneId).HasColumnName("TimeZoneId").HasColumnType("nvarchar(100)").HasDefaultValueSql("(N'Egypt Standard Time')").IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

