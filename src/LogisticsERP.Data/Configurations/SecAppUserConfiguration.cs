using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecAppUserConfiguration:IEntityTypeConfiguration<SecAppUser> {
 public void Configure(EntityTypeBuilder<SecAppUser> b) {
  b.ToTable("AppUser","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.UserID);
  b.Property(e=>e.UserID).HasColumnName("UserID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Username).HasColumnName("Username").HasColumnType("nvarchar(100)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Email).HasColumnName("Email").HasColumnType("nvarchar(254)").ValueGeneratedNever();
  b.Property(e=>e.PasswordHash).HasColumnName("PasswordHash").HasColumnType("varbinary(512)").ValueGeneratedNever();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").HasDefaultValueSql("(N'ACTIVE')").IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
  b.Property(e=>e.LastLoginAt).HasColumnName("LastLoginAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

