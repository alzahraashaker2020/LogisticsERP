using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecApiUserBranchAccessConfiguration:IEntityTypeConfiguration<SecApiUserBranchAccess> {
 public void Configure(EntityTypeBuilder<SecApiUserBranchAccess> b) {
  b.ToTable("ApiUserBranchAccess","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.UserID);
  b.Property(e=>e.UserID).HasColumnName("UserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
  b.Property(e=>e.CreatedBy).HasColumnName("CreatedBy").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(7)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ModifiedBy).HasColumnName("ModifiedBy").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ModifiedAt).HasColumnName("ModifiedAt").HasColumnType("datetime2(7)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

