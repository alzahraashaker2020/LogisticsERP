using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsCustomerRefundConfiguration:IEntityTypeConfiguration<OpsCustomerRefund> {
 public void Configure(EntityTypeBuilder<OpsCustomerRefund> b) {
  b.ToTable("CustomerRefund","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CustomerRefundID);
  b.Property(e=>e.CustomerRefundID).HasColumnName("CustomerRefundID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PostDeliveryReturnID).HasColumnName("PostDeliveryReturnID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FinancialAccountID).HasColumnName("FinancialAccountID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Method).HasColumnName("Method").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Reference).HasColumnName("Reference").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestID).HasColumnName("RequestID").HasColumnType("uniqueidentifier").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PayloadHash).HasColumnName("PayloadHash").HasColumnType("binary(32)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RefundedByUserID).HasColumnName("RefundedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RefundedAt).HasColumnName("RefundedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

