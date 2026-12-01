using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsCashHandoverConfiguration:IEntityTypeConfiguration<OpsCashHandover> {
 public void Configure(EntityTypeBuilder<OpsCashHandover> b) {
  b.ToTable("CashHandover","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CashHandoverID);
  b.Property(e=>e.CashHandoverID).HasColumnName("CashHandoverID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.HandoverNo).HasColumnName("HandoverNo").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.HolderType).HasColumnName("HolderType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.ExpectedAmount).HasColumnName("ExpectedAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.HandedOverAmount).HasColumnName("HandedOverAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.DifferenceAmount).HasColumnName("DifferenceAmount").HasColumnType("decimal(19,2)").HasComputedColumnSql("([ExpectedAmount]-[HandedOverAmount])");
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReceivedByUserID).HasColumnName("ReceivedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.HandoverAt).HasColumnName("HandoverAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
  b.Property(e=>e.SubmittedAmount).HasColumnName("SubmittedAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever();
  b.Property(e=>e.ConfirmedAmount).HasColumnName("ConfirmedAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever();
  b.Property(e=>e.ConfirmedAt).HasColumnName("ConfirmedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.ConfirmationByUserID).HasColumnName("ConfirmationByUserID").HasColumnType("bigint").ValueGeneratedNever();
 }
}

