using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsApiPostReturnContextConfiguration:IEntityTypeConfiguration<OpsApiPostReturnContext> {
 public void Configure(EntityTypeBuilder<OpsApiPostReturnContext> b) {
  b.ToTable("ApiPostReturnContext","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.PostDeliveryReturnID);
  b.Property(e=>e.PostDeliveryReturnID).HasColumnName("PostDeliveryReturnID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.SourceAssignmentID).HasColumnName("SourceAssignmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
 }
}

