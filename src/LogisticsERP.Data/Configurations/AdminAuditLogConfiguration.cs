using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class AdminAuditLogConfiguration:IEntityTypeConfiguration<AdminAuditLog> {
 public void Configure(EntityTypeBuilder<AdminAuditLog> b) {
  b.ToTable("AuditLog","admin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AuditLogID);
  b.Property(e=>e.AuditLogID).HasColumnName("AuditLogID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.UserID).HasColumnName("UserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.EntityType).HasColumnName("EntityType").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EntityID).HasColumnName("EntityID").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActionCode).HasColumnName("ActionCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.OldValueJson).HasColumnName("OldValueJson").HasColumnType("nvarchar(max)").ValueGeneratedNever();
  b.Property(e=>e.NewValueJson).HasColumnName("NewValueJson").HasColumnType("nvarchar(max)").ValueGeneratedNever();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.IPAddress).HasColumnName("IPAddress").HasColumnType("varchar(45)").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

