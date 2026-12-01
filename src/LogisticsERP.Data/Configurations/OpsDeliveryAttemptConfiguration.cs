using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsDeliveryAttemptConfiguration:IEntityTypeConfiguration<OpsDeliveryAttempt> {
 public void Configure(EntityTypeBuilder<OpsDeliveryAttempt> b) {
  b.ToTable("DeliveryAttempt","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.DeliveryAttemptID);
  b.Property(e=>e.DeliveryAttemptID).HasColumnName("DeliveryAttemptID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignmentID).HasColumnName("AssignmentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AttemptNo).HasColumnName("AttemptNo").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ResultCode).HasColumnName("ResultCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FailureReasonCode).HasColumnName("FailureReasonCode").HasColumnType("nvarchar(50)").ValueGeneratedNever();
  b.Property(e=>e.AttemptAt).HasColumnName("AttemptAt").HasColumnType("datetime2(0)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReceiverName).HasColumnName("ReceiverName").HasColumnType("nvarchar(200)").ValueGeneratedNever();
  b.Property(e=>e.Notes).HasColumnName("Notes").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
 }
}

