using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsPostDeliveryReturnHistoryConfiguration:IEntityTypeConfiguration<OpsPostDeliveryReturnHistory> {
 public void Configure(EntityTypeBuilder<OpsPostDeliveryReturnHistory> b) {
  b.ToTable("PostDeliveryReturnHistory","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.PostDeliveryReturnHistoryID);
  b.Property(e=>e.PostDeliveryReturnHistoryID).HasColumnName("PostDeliveryReturnHistoryID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.PostDeliveryReturnID).HasColumnName("PostDeliveryReturnID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FromStatus).HasColumnName("FromStatus").HasColumnType("nvarchar(30)").ValueGeneratedNever();
  b.Property(e=>e.ToStatus).HasColumnName("ToStatus").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActionCode).HasColumnName("ActionCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActorUserID).HasColumnName("ActorUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Notes).HasColumnName("Notes").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
  b.Property(e=>e.OccurredAt).HasColumnName("OccurredAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

