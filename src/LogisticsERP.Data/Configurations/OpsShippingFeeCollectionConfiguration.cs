using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsShippingFeeCollectionConfiguration:IEntityTypeConfiguration<OpsShippingFeeCollection> {
 public void Configure(EntityTypeBuilder<OpsShippingFeeCollection> b) {
  b.ToTable("ShippingFeeCollection","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ShippingFeeCollectionID);
  b.Property(e=>e.ShippingFeeCollectionID).HasColumnName("ShippingFeeCollectionID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignmentID).HasColumnName("AssignmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.HolderType).HasColumnName("HolderType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestID).HasColumnName("RequestID").HasColumnType("uniqueidentifier").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReferenceNo).HasColumnName("ReferenceNo").HasColumnType("nvarchar(100)").ValueGeneratedNever();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CollectionAt).HasColumnName("CollectionAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

