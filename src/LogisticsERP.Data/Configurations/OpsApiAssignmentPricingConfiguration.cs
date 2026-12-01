using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsApiAssignmentPricingConfiguration:IEntityTypeConfiguration<OpsApiAssignmentPricing> {
 public void Configure(EntityTypeBuilder<OpsApiAssignmentPricing> b) {
  b.ToTable("ApiAssignmentPricing","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AssignmentID);
  b.Property(e=>e.AssignmentID).HasColumnName("AssignmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PriceType).HasColumnName("PriceType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PriceID).HasColumnName("PriceID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Fee).HasColumnName("Fee").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CancelReason).HasColumnName("CancelReason").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
  b.Property(e=>e.CancelledBy).HasColumnName("CancelledBy").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CancelledAt).HasColumnName("CancelledAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
 }
}

