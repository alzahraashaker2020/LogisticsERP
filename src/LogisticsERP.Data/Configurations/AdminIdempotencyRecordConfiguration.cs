using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class AdminIdempotencyRecordConfiguration:IEntityTypeConfiguration<AdminIdempotencyRecord> {
 public void Configure(EntityTypeBuilder<AdminIdempotencyRecord> b) {
  b.ToTable("IdempotencyRecord","admin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.IdempotencyRecordID);
  b.Property(e=>e.IdempotencyRecordID).HasColumnName("IdempotencyRecordID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.OperationCode).HasColumnName("OperationCode").HasColumnType("nvarchar(80)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActorScope).HasColumnName("ActorScope").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IdempotencyKey).HasColumnName("IdempotencyKey").HasColumnType("nvarchar(128)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RequestHash).HasColumnName("RequestHash").HasColumnType("varbinary(32)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ResponseStatusCode).HasColumnName("ResponseStatusCode").HasColumnType("int").ValueGeneratedNever();
  b.Property(e=>e.ResponseJson).HasColumnName("ResponseJson").HasColumnType("nvarchar(max)").ValueGeneratedNever();
  b.Property(e=>e.ProcessingStatus).HasColumnName("ProcessingStatus").HasColumnType("nvarchar(20)").HasDefaultValueSql("(N'PROCESSING')").IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.CompletedAt).HasColumnName("CompletedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
 }
}

