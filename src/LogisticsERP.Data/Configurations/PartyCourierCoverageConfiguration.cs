using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class PartyCourierCoverageConfiguration:IEntityTypeConfiguration<PartyCourierCoverage> {
 public void Configure(EntityTypeBuilder<PartyCourierCoverage> b) {
  b.ToTable("CourierCoverage","party",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CourierCoverageID);
  b.Property(e=>e.CourierCoverageID).HasColumnName("CourierCoverageID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CourierID).HasColumnName("CourierID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.GovernorateID).HasColumnName("GovernorateID").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AreaID).HasColumnName("AreaID").HasColumnType("int").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").HasSentinel(true).IsRequired();
 }
}

