using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsAssignmentConfiguration:IEntityTypeConfiguration<OpsAssignment> {
 public void Configure(EntityTypeBuilder<OpsAssignment> b) {
  b.ToTable("Assignment","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AssignmentID);
  b.Property(e=>e.AssignmentID).HasColumnName("AssignmentID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.ShipmentID).HasColumnName("ShipmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssigneeType).HasColumnName("AssigneeType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AssignedByUserID).HasColumnName("AssignedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignedAt).HasColumnName("AssignedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ReceiptConfirmedAt).HasColumnName("ReceiptConfirmedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReassignmentReasonCode).HasColumnName("ReassignmentReasonCode").HasColumnType("nvarchar(50)").ValueGeneratedNever();
 }
}

