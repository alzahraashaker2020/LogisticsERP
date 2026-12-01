using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class DbosysdiagramsConfiguration:IEntityTypeConfiguration<Dbosysdiagrams> {
 public void Configure(EntityTypeBuilder<Dbosysdiagrams> b) {
  b.ToTable("sysdiagrams","dbo",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.diagram_id);
  b.Property(e=>e.name).HasColumnName("name").HasColumnType("nvarchar(128)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.principal_id).HasColumnName("principal_id").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.diagram_id).HasColumnName("diagram_id").HasColumnType("int").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.version).HasColumnName("version").HasColumnType("int").ValueGeneratedNever();
  b.Property(e=>e.definition).HasColumnName("definition").HasColumnType("varbinary(max)").ValueGeneratedNever();
 }
}

