using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class PartyCourierConfiguration:IEntityTypeConfiguration<PartyCourier> {
 public void Configure(EntityTypeBuilder<PartyCourier> b) {
  b.ToTable("Courier","party",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CourierID);
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierCode).HasColumnName("CourierCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Name).HasColumnName("Name").HasColumnType("nvarchar(200)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Mobile).HasColumnName("Mobile").HasColumnType("nvarchar(30)").ValueGeneratedNever();
  b.Property(e=>e.NationalID).HasColumnName("NationalID").HasColumnType("nvarchar(30)").ValueGeneratedNever();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").HasDefaultValueSql("(N'ACTIVE')").IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").HasSentinel(true).IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

