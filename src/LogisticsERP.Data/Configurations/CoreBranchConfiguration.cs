using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class CoreBranchConfiguration:IEntityTypeConfiguration<CoreBranch> {
 public void Configure(EntityTypeBuilder<CoreBranch> b) {
  b.ToTable("Branch","core",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.BranchID);
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchCode).HasColumnName("BranchCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Name).HasColumnName("Name").HasColumnType("nvarchar(200)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Address).HasColumnName("Address").HasColumnType("nvarchar(500)").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").HasSentinel(true).IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

