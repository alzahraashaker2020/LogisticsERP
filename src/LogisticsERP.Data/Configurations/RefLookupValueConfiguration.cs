using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class RefLookupValueConfiguration:IEntityTypeConfiguration<RefLookupValue> {
 public void Configure(EntityTypeBuilder<RefLookupValue> b) {
  b.ToTable("LookupValue","ref",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.LookupValueID);
  b.Property(e=>e.LookupValueID).HasColumnName("LookupValueID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.LookupTypeCode).HasColumnName("LookupTypeCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.ValueCode).HasColumnName("ValueCode").HasColumnType("nvarchar(50)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.NameEn).HasColumnName("NameEn").HasColumnType("nvarchar(150)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.NameAr).HasColumnName("NameAr").HasColumnType("nvarchar(150)").ValueGeneratedNever();
  b.Property(e=>e.SortOrder).HasColumnName("SortOrder").HasColumnType("int").HasDefaultValueSql("((0))").IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

