using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinPaymentConfiguration:IEntityTypeConfiguration<FinPayment> {
 public void Configure(EntityTypeBuilder<FinPayment> b) {
  b.ToTable("Payment","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.PaymentID);
  b.Property(e=>e.PaymentID).HasColumnName("PaymentID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.FinancialAccountID).HasColumnName("FinancialAccountID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PaymentNo).HasColumnName("PaymentNo").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PaymentMethodCode).HasColumnName("PaymentMethodCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReferenceNo).HasColumnName("ReferenceNo").HasColumnType("nvarchar(100)").ValueGeneratedNever();
  b.Property(e=>e.PaidAt).HasColumnName("PaidAt").HasColumnType("datetime2(0)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").HasDefaultValueSql("(N'DRAFT')").IsRequired();
  b.Property(e=>e.ConfirmedAt).HasColumnName("ConfirmedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.ConfirmedByUserID).HasColumnName("ConfirmedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.ReversalOfPaymentID).HasColumnName("ReversalOfPaymentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

