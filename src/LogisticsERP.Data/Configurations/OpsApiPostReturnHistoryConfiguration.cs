using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsApiPostReturnHistoryConfiguration:IEntityTypeConfiguration<OpsApiPostReturnHistory> {
 public void Configure(EntityTypeBuilder<OpsApiPostReturnHistory> b) {
  b.ToTable("ApiPostReturnHistory","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ID);
  b.Property(e=>e.ID).HasColumnName("ID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.PostDeliveryReturnID).HasColumnName("PostDeliveryReturnID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActionCode).HasColumnName("ActionCode").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FromStatus).HasColumnName("FromStatus").HasColumnType("nvarchar(30)").ValueGeneratedNever();
  b.Property(e=>e.ToStatus).HasColumnName("ToStatus").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActorID).HasColumnName("ActorID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Notes).HasColumnName("Notes").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
  b.Property(e=>e.OccurredAt).HasColumnName("OccurredAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

