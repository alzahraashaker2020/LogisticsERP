using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsReturnPickupAssignmentConfiguration:IEntityTypeConfiguration<OpsReturnPickupAssignment> {
 public void Configure(EntityTypeBuilder<OpsReturnPickupAssignment> b) {
  b.ToTable("ReturnPickupAssignment","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ReturnPickupAssignmentID);
  b.Property(e=>e.ReturnPickupAssignmentID).HasColumnName("ReturnPickupAssignmentID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.PostDeliveryReturnID).HasColumnName("PostDeliveryReturnID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignedByUserID).HasColumnName("AssignedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignedAt).HasColumnName("AssignedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ReceivedAt).HasColumnName("ReceivedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
 }
}

