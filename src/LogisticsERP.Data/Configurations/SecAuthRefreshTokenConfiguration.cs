using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecAuthRefreshTokenConfiguration:IEntityTypeConfiguration<SecAuthRefreshToken> {
 public void Configure(EntityTypeBuilder<SecAuthRefreshToken> b) {
  b.ToTable("AuthRefreshToken","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.TokenID);
  b.Property(e=>e.TokenID).HasColumnName("TokenID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.UserID).HasColumnName("UserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.TokenHash).HasColumnName("TokenHash").HasColumnType("varbinary(32)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.FamilyID).HasColumnName("FamilyID").HasColumnType("uniqueidentifier").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ExpiresAt).HasColumnName("ExpiresAt").HasColumnType("datetime2(0)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.RevokedAt).HasColumnName("RevokedAt").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ReplacedByTokenID).HasColumnName("ReplacedByTokenID").HasColumnType("bigint").ValueGeneratedNever();
 }
}

