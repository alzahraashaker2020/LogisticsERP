using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsCollectionReversalControlConfiguration:IEntityTypeConfiguration<OpsCollectionReversalControl> {
 public void Configure(EntityTypeBuilder<OpsCollectionReversalControl> b) {
  b.ToTable("CollectionReversalControl","ops",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.CollectionID);
  b.Property(e=>e.CollectionID).HasColumnName("CollectionID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ReservedReversalAmount).HasColumnName("ReservedReversalAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.PostedReversalAmount).HasColumnName("PostedReversalAmount").HasColumnType("decimal(18,2)").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.RowVersion).HasColumnName("RowVersion").HasColumnType("timestamp").IsRowVersion().IsRequired();
 }
}

