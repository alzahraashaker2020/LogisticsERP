using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class AdminImportBatchConfiguration:IEntityTypeConfiguration<AdminImportBatch> {
 public void Configure(EntityTypeBuilder<AdminImportBatch> b) {
  b.ToTable("ImportBatch","admin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ImportBatchID);
  b.Property(e=>e.ImportBatchID).HasColumnName("ImportBatchID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.MerchantID).HasColumnName("MerchantID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.TemplateTypeCode).HasColumnName("TemplateTypeCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.TemplateVersion).HasColumnName("TemplateVersion").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FileName).HasColumnName("FileName").HasColumnType("nvarchar(260)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.TotalRows).HasColumnName("TotalRows").HasColumnType("int").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.SuccessRows).HasColumnName("SuccessRows").HasColumnType("int").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.FailedRows).HasColumnName("FailedRows").HasColumnType("int").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

