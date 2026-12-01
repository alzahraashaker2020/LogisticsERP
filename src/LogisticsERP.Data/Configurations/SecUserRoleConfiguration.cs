using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecUserRoleConfiguration:IEntityTypeConfiguration<SecUserRole> {
 public void Configure(EntityTypeBuilder<SecUserRole> b) {
  b.ToTable("UserRole","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>new{e.UserID,e.RoleID});
  b.Property(e=>e.UserID).HasColumnName("UserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RoleID).HasColumnName("RoleID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignedAt).HasColumnName("AssignedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

