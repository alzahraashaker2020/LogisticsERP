using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsCollectionTransactionConfiguration:IEntityTypeConfiguration<OpsCollectionTransaction> {
 public void Configure(EntityTypeBuilder<OpsCollectionTransaction> b) {
  b.ToTable("CollectionTransaction","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CollectionID);
  b.Property(e=>e.CollectionID).HasColumnName("CollectionID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.DeliveryAttemptID).HasColumnName("DeliveryAttemptID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.Amount).HasColumnName("Amount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CollectedByType).HasColumnName("CollectedByType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CollectedByUserID).HasColumnName("CollectedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.PaymentMethodCode).HasColumnName("PaymentMethodCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReferenceNo).HasColumnName("ReferenceNo").HasColumnType("nvarchar(100)").ValueGeneratedNever();
  b.Property(e=>e.CollectionAt).HasColumnName("CollectionAt").HasColumnType("datetime2(0)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReversalOfCollectionID).HasColumnName("ReversalOfCollectionID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

