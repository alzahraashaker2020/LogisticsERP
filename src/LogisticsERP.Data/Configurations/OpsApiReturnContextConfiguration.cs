using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsApiReturnContextConfiguration:IEntityTypeConfiguration<OpsApiReturnContext> {
 public void Configure(EntityTypeBuilder<OpsApiReturnContext> b) {
  b.ToTable("ApiReturnContext","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ReturnRequestID);
  b.Property(e=>e.ReturnRequestID).HasColumnName("ReturnRequestID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.SourceStatusCode).HasColumnName("SourceStatusCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AssignmentID).HasColumnName("AssignmentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
 }
}

