using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsApiDeliveryScheduleConfiguration:IEntityTypeConfiguration<OpsApiDeliverySchedule> {
 public void Configure(EntityTypeBuilder<OpsApiDeliverySchedule> b) {
  b.ToTable("ApiDeliverySchedule","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.DeliveryAttemptID);
  b.Property(e=>e.DeliveryAttemptID).HasColumnName("DeliveryAttemptID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ScheduledAt).HasColumnName("ScheduledAt").HasColumnType("datetime2(7)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RecordedBy).HasColumnName("RecordedBy").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RecordedAt).HasColumnName("RecordedAt").HasColumnType("datetime2(7)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

