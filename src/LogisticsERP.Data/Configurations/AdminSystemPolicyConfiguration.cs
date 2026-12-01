using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class AdminSystemPolicyConfiguration:IEntityTypeConfiguration<AdminSystemPolicy> {
 public void Configure(EntityTypeBuilder<AdminSystemPolicy> b) {
  b.ToTable("SystemPolicy","admin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.SystemPolicyID);
  b.Property(e=>e.SystemPolicyID).HasColumnName("SystemPolicyID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PolicyCode).HasColumnName("PolicyCode").HasColumnType("nvarchar(60)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ValueTypeCode).HasColumnName("ValueTypeCode").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PolicyValue).HasColumnName("PolicyValue").HasColumnType("nvarchar(max)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.VersionNo).HasColumnName("VersionNo").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EffectiveFrom).HasColumnName("EffectiveFrom").HasColumnType("datetime2(0)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EffectiveTo).HasColumnName("EffectiveTo").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

