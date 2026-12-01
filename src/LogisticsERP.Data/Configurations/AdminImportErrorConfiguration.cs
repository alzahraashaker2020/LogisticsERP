using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class AdminImportErrorConfiguration:IEntityTypeConfiguration<AdminImportError> {
 public void Configure(EntityTypeBuilder<AdminImportError> b) {
  b.ToTable("ImportError","admin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ImportErrorID);
  b.Property(e=>e.ImportErrorID).HasColumnName("ImportErrorID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ImportBatchID).HasColumnName("ImportBatchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RowNo).HasColumnName("RowNo").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ColumnName).HasColumnName("ColumnName").HasColumnType("nvarchar(128)").ValueGeneratedNever();
  b.Property(e=>e.ErrorCode).HasColumnName("ErrorCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ErrorMessage).HasColumnName("ErrorMessage").HasColumnType("nvarchar(1000)").ValueGeneratedNever().IsRequired();
 }
}

