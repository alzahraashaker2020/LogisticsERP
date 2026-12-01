using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class AdminImportRowConfiguration:IEntityTypeConfiguration<AdminImportRow> {
 public void Configure(EntityTypeBuilder<AdminImportRow> b) {
  b.ToTable("ImportRow","admin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ImportRowID);
  b.Property(e=>e.ImportRowID).HasColumnName("ImportRowID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ImportBatchID).HasColumnName("ImportBatchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RowNo).HasColumnName("RowNo").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.SourcePayloadJson).HasColumnName("SourcePayloadJson").HasColumnType("nvarchar(max)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ValidationStatus).HasColumnName("ValidationStatus").HasColumnType("nvarchar(20)").HasDefaultValueSql("(N'PENDING')").IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.RowErrorJson).HasColumnName("RowErrorJson").HasColumnType("nvarchar(max)").ValueGeneratedNever();
  b.Property(e=>e.ConfirmedAt).HasColumnName("ConfirmedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

