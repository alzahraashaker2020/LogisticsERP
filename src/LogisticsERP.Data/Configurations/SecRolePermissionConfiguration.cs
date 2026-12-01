using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecRolePermissionConfiguration:IEntityTypeConfiguration<SecRolePermission> {
 public void Configure(EntityTypeBuilder<SecRolePermission> b) {
  b.ToTable("RolePermission","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>new{e.RoleID,e.PermissionID});
  b.Property(e=>e.RoleID).HasColumnName("RoleID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PermissionID).HasColumnName("PermissionID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

