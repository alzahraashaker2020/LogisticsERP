using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinSettlementApprovalHistoryConfiguration:IEntityTypeConfiguration<FinSettlementApprovalHistory> {
 public void Configure(EntityTypeBuilder<FinSettlementApprovalHistory> b) {
  b.ToTable("SettlementApprovalHistory","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.SettlementApprovalHistoryID);
  b.Property(e=>e.SettlementApprovalHistoryID).HasColumnName("SettlementApprovalHistoryID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.SettlementID).HasColumnName("SettlementID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FromStatus).HasColumnName("FromStatus").HasColumnType("nvarchar(30)").ValueGeneratedNever();
  b.Property(e=>e.ToStatus).HasColumnName("ToStatus").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActionCode).HasColumnName("ActionCode").HasColumnType("nvarchar(40)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActorUserID).HasColumnName("ActorUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Reason).HasColumnName("Reason").HasColumnType("nvarchar(1000)").ValueGeneratedNever();
  b.Property(e=>e.OccurredAt).HasColumnName("OccurredAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

