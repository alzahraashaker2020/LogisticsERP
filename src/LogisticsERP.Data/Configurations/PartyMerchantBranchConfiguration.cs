using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class PartyMerchantBranchConfiguration:IEntityTypeConfiguration<PartyMerchantBranch> {
 public void Configure(EntityTypeBuilder<PartyMerchantBranch> b) {
  b.ToTable("MerchantBranch","party",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.MerchantBranchID);
  b.Property(e=>e.MerchantBranchID).HasColumnName("MerchantBranchID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.MerchantID).HasColumnName("MerchantID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsDefault).HasColumnName("IsDefault").HasColumnType("bit").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").HasSentinel(true).IsRequired();
 }
}

