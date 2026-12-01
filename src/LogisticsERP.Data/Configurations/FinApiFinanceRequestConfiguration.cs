using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinApiFinanceRequestConfiguration:IEntityTypeConfiguration<FinApiFinanceRequest> {
 public void Configure(EntityTypeBuilder<FinApiFinanceRequest> b) {
  b.ToTable("ApiFinanceRequest","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>new{e.CompanyID,e.Operation,e.RequestID});
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Operation).HasColumnName("Operation").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestID).HasColumnName("RequestID").HasColumnType("uniqueidentifier").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PayloadHash).HasColumnName("PayloadHash").HasColumnType("binary(32)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EntityID).HasColumnName("EntityID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
 }
}

