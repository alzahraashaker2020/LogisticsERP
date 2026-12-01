using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class FinFinancialAccountConfiguration:IEntityTypeConfiguration<FinFinancialAccount> {
 public void Configure(EntityTypeBuilder<FinFinancialAccount> b) {
  b.ToTable("FinancialAccount","fin",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.FinancialAccountID);
  b.Property(e=>e.FinancialAccountID).HasColumnName("FinancialAccountID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PartyType).HasColumnName("PartyType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.MerchantID).HasColumnName("MerchantID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AccountCode).HasColumnName("AccountCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
  b.Property(e=>e.AccountTypeCode).HasColumnName("AccountTypeCode").HasColumnType("nvarchar(40)").HasDefaultValueSql("(N'LEGACY_UNCLASSIFIED')").IsRequired();
 }
}

