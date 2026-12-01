using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecPermissionConfiguration:IEntityTypeConfiguration<SecPermission> {
 public void Configure(EntityTypeBuilder<SecPermission> b) {
  b.ToTable("Permission","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.PermissionID);
  b.Property(e=>e.PermissionID).HasColumnName("PermissionID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.PermissionCode).HasColumnName("PermissionCode").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Description).HasColumnName("Description").HasColumnType("nvarchar(250)").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

