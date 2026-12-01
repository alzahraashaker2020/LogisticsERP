using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsShipmentConfiguration:IEntityTypeConfiguration<OpsShipment> {
 public void Configure(EntityTypeBuilder<OpsShipment> b) {
  b.ToTable("Shipment","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ShipmentID);
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.MerchantID).HasColumnName("MerchantID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReceivingWarehouseID).HasColumnName("ReceivingWarehouseID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.GovernorateID).HasColumnName("GovernorateID").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AreaID).HasColumnName("AreaID").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.TrackingNo).HasColumnName("TrackingNo").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BarcodeValue).HasColumnName("BarcodeValue").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.MerchantOrderNo).HasColumnName("MerchantOrderNo").HasColumnType("nvarchar(100)").ValueGeneratedNever();
  b.Property(e=>e.CustomerName).HasColumnName("CustomerName").HasColumnType("nvarchar(200)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CustomerMobile).HasColumnName("CustomerMobile").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CustomerAddress).HasColumnName("CustomerAddress").HasColumnType("nvarchar(500)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.OrderAmount).HasColumnName("OrderAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ItemCount).HasColumnName("ItemCount").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ShipmentDescription).HasColumnName("ShipmentDescription").HasColumnType("nvarchar(500)").ValueGeneratedNever();
  b.Property(e=>e.CurrentStatusCode).HasColumnName("CurrentStatusCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CurrentLocationType).HasColumnName("CurrentLocationType").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsLockedForMerchantEdit).HasColumnName("IsLockedForMerchantEdit").HasColumnType("bit").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ReceivedAt).HasColumnName("ReceivedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

