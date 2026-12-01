using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class AuditFinancialChangeLogConfiguration:IEntityTypeConfiguration<AuditFinancialChangeLog> {
 public void Configure(EntityTypeBuilder<AuditFinancialChangeLog> b) {
  b.ToTable("FinancialChangeLog","audit",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AuditID);
  b.Property(e=>e.AuditID).HasColumnName("AuditID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.EventUTC).HasColumnName("EventUTC").HasColumnType("datetime2(3)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.TableName).HasColumnName("TableName").HasColumnType("nvarchar(128)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Operation).HasColumnName("Operation").HasColumnType("nvarchar(10)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EntityID).HasColumnName("EntityID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.ActorUserID).HasColumnName("ActorUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.SqlLogin).HasColumnName("SqlLogin").HasColumnType("nvarchar(128)").HasDefaultValueSql("(original_login())").IsRequired();
  b.Property(e=>e.SessionID).HasColumnName("SessionID").HasColumnType("int").HasDefaultValueSql("(@@spid)").IsRequired();
  b.Property(e=>e.OldState).HasColumnName("OldState").HasColumnType("nvarchar(max)").ValueGeneratedNever();
  b.Property(e=>e.NewState).HasColumnName("NewState").HasColumnType("nvarchar(max)").ValueGeneratedNever();
 }
}

