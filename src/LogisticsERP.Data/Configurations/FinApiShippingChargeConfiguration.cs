using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinApiShippingChargeConfiguration:IEntityTypeConfiguration<FinApiShippingCharge> {
 public void Configure(EntityTypeBuilder<FinApiShippingCharge> b) {
  b.ToTable("ApiShippingCharge","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ShipmentID);
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignmentID).HasColumnName("AssignmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.HolderType).HasColumnName("HolderType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.FeeDue).HasColumnName("FeeDue").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.HolderShare).HasColumnName("HolderShare").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CompanyShare).HasColumnName("CompanyShare").HasColumnType("decimal(19,2)").HasComputedColumnSql("([FeeDue]-[HolderShare])");
  b.Property(e=>e.CustomerCollected).HasColumnName("CustomerCollected").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.MerchantCharged).HasColumnName("MerchantCharged").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.FinalizedAt).HasColumnName("FinalizedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
 }
}

