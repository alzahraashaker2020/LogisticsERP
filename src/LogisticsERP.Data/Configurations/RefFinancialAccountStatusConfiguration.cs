using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class RefFinancialAccountStatusConfiguration:IEntityTypeConfiguration<RefFinancialAccountStatus> {
 public void Configure(EntityTypeBuilder<RefFinancialAccountStatus> b) {
  b.ToTable("FinancialAccountStatus","ref",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.StatusCode);
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.StatusName).HasColumnName("StatusName").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

