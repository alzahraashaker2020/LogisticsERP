using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class PriceCourierPriceConfiguration:IEntityTypeConfiguration<PriceCourierPrice> {
 public void Configure(EntityTypeBuilder<PriceCourierPrice> b) {
  b.ToTable("CourierPrice","price",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CourierPriceID);
  b.Property(e=>e.CourierPriceID).HasColumnName("CourierPriceID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.GovernorateID).HasColumnName("GovernorateID").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AreaID).HasColumnName("AreaID").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.CourierFee).HasColumnName("CourierFee").HasColumnType("decimal(18,2)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EffectiveFrom).HasColumnName("EffectiveFrom").HasColumnType("datetime2(0)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.EffectiveTo).HasColumnName("EffectiveTo").HasColumnType("datetime2(0)").ValueGeneratedNever();
  b.Property(e=>e.VersionNo).HasColumnName("VersionNo").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

