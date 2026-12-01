using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinApiCustomerRefundReservationConfiguration:IEntityTypeConfiguration<FinApiCustomerRefundReservation> {
 public void Configure(EntityTypeBuilder<FinApiCustomerRefundReservation> b) {
  b.ToTable("ApiCustomerRefundReservation","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>new{e.CustomerRefundID,e.SettlementID});
  b.Property(e=>e.CustomerRefundID).HasColumnName("CustomerRefundID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.SettlementID).HasColumnName("SettlementID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Status).HasColumnName("Status").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
 }
}

