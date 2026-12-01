using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecApiUserPartyAccessConfiguration:IEntityTypeConfiguration<SecApiUserPartyAccess> {
 public void Configure(EntityTypeBuilder<SecApiUserPartyAccess> b) {
  b.ToTable("ApiUserPartyAccess","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.UserID);
  b.Property(e=>e.UserID).HasColumnName("UserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PartyType).HasColumnName("PartyType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.MerchantID).HasColumnType("bigint");
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
  b.Property(e=>e.CreatedBy).HasColumnName("CreatedBy").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(7)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.ModifiedBy).HasColumnName("ModifiedBy").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ModifiedAt).HasColumnName("ModifiedAt").HasColumnType("datetime2(7)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}


