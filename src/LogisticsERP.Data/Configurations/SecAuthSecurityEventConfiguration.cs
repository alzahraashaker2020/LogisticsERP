using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecAuthSecurityEventConfiguration:IEntityTypeConfiguration<SecAuthSecurityEvent> {
 public void Configure(EntityTypeBuilder<SecAuthSecurityEvent> b) {
  b.ToTable("AuthSecurityEvent","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.EventID);
  b.Property(e=>e.EventID).HasColumnName("EventID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.UserID).HasColumnName("UserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.EventCode).HasColumnName("EventCode").HasColumnType("nvarchar(60)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.OccurredAt).HasColumnName("OccurredAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.CorrelationId).HasColumnName("CorrelationId").HasColumnType("nvarchar(100)").ValueGeneratedNever();
  b.Property(e=>e.Details).HasColumnName("Details").HasColumnType("nvarchar(500)").ValueGeneratedNever();
 }
}

