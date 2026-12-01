using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsApiCashRequestConfiguration:IEntityTypeConfiguration<OpsApiCashRequest> {
 public void Configure(EntityTypeBuilder<OpsApiCashRequest> b) {
  b.ToTable("ApiCashRequest","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>new{e.CompanyID,e.RequestID});
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestID).HasColumnName("RequestID").HasColumnType("uniqueidentifier").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.OperationCode).HasColumnName("OperationCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestHash).HasColumnName("RequestHash").HasColumnType("binary(32)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CollectionID).HasColumnName("CollectionID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CashHandoverID).HasColumnName("CashHandoverID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

