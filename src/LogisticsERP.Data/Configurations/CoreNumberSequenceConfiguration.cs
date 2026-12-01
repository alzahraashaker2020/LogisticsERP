using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class CoreNumberSequenceConfiguration:IEntityTypeConfiguration<CoreNumberSequence> {
 public void Configure(EntityTypeBuilder<CoreNumberSequence> b) {
  b.ToTable("NumberSequence","core",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.NumberSequenceID);
  b.Property(e=>e.NumberSequenceID).HasColumnName("NumberSequenceID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.DocumentTypeCode).HasColumnName("DocumentTypeCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Prefix).HasColumnName("Prefix").HasColumnType("nvarchar(20)").ValueGeneratedNever();
  b.Property(e=>e.NextNumber).HasColumnName("NextNumber").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.NumberLength).HasColumnName("NumberLength").HasColumnType("tinyint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ResetPolicyCode).HasColumnName("ResetPolicyCode").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.LastResetPeriod).HasColumnName("LastResetPeriod").HasColumnType("nvarchar(10)").ValueGeneratedNever();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

