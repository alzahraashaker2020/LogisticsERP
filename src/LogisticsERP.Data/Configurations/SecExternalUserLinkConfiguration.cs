using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class SecExternalUserLinkConfiguration:IEntityTypeConfiguration<SecExternalUserLink> {
 public void Configure(EntityTypeBuilder<SecExternalUserLink> b) {
  b.ToTable("ExternalUserLink","sec",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.ExternalUserLinkID);
  b.Property(e=>e.ExternalUserLinkID).HasColumnName("ExternalUserLinkID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.UserID).HasColumnName("UserID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.PartyType).HasColumnName("PartyType").HasColumnType("nvarchar(20)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.MerchantID).HasColumnName("MerchantID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
 }
}

