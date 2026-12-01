using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinCashReconciliationConfiguration:IEntityTypeConfiguration<FinCashReconciliation> {
 public void Configure(EntityTypeBuilder<FinCashReconciliation> b) {
  b.ToTable("CashReconciliation","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CashReconciliationID);
  b.Property(e=>e.CashReconciliationID).HasColumnName("CashReconciliationID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CashHandoverID).HasColumnName("CashHandoverID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.ExpectedAmount).HasColumnName("ExpectedAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ActualAmount).HasColumnName("ActualAmount").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.DifferenceAmount).HasColumnName("DifferenceAmount").HasColumnType("decimal(19,2)").HasComputedColumnSql("([ActualAmount]-[ExpectedAmount])");
  b.Property(e=>e.ReasonCode).HasColumnName("ReasonCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").HasDefaultValueSql("(N'DRAFT')").IsRequired();
  b.Property(e=>e.CreatedByUserID).HasColumnName("CreatedByUserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ApprovedByUserID).HasColumnName("ApprovedByUserID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ApprovedAt).HasColumnName("ApprovedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

