using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecRoleConfiguration:IEntityTypeConfiguration<SecRole> {
 public void Configure(EntityTypeBuilder<SecRole> b) {
  b.ToTable("Role","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.RoleID);
  b.Property(e=>e.RoleID).HasColumnName("RoleID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RoleCode).HasColumnName("RoleCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Name).HasColumnName("Name").HasColumnType("nvarchar(150)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

