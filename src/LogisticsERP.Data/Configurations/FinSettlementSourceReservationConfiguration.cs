using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinSettlementSourceReservationConfiguration:IEntityTypeConfiguration<FinSettlementSourceReservation> {
 public void Configure(EntityTypeBuilder<FinSettlementSourceReservation> b) {
  b.ToTable("SettlementSourceReservation","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.SettlementSourceReservationID);
  b.Property(e=>e.SettlementSourceReservationID).HasColumnName("SettlementSourceReservationID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.SettlementID).HasColumnName("SettlementID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EligibilityAllocationID).HasColumnName("EligibilityAllocationID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.ShippingFeeRecoveryID).HasColumnName("ShippingFeeRecoveryID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReservationStatus).HasColumnName("ReservationStatus").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

