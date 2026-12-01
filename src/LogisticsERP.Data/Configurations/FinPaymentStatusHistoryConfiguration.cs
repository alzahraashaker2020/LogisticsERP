using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinPaymentStatusHistoryConfiguration:IEntityTypeConfiguration<FinPaymentStatusHistory> {
 public void Configure(EntityTypeBuilder<FinPaymentStatusHistory> b) {
  b.ToTable("PaymentStatusHistory","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.PaymentStatusHistoryID);
  b.Property(e=>e.PaymentStatusHistoryID).HasColumnName("PaymentStatusHistoryID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.PaymentID).HasColumnName("PaymentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FromStatus).HasColumnName("FromStatus").HasColumnType("nvarchar(30)").ValueGeneratedNever();
  b.Property(e=>e.ToStatus).HasColumnName("ToStatus").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActorUserID).HasColumnName("ActorUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EvidenceReference).HasColumnName("EvidenceReference").HasColumnType("nvarchar(260)").ValueGeneratedNever();
  b.Property(e=>e.OccurredAt).HasColumnName("OccurredAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

