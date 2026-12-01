using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsSortingBatchConfiguration:IEntityTypeConfiguration<OpsSortingBatch> {
 public void Configure(EntityTypeBuilder<OpsSortingBatch> b) {
  b.ToTable("SortingBatch","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.SortingBatchID);
  b.Property(e=>e.SortingBatchID).HasColumnName("SortingBatchID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.WarehouseID).HasColumnName("WarehouseID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BatchNo).HasColumnName("BatchNo").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

