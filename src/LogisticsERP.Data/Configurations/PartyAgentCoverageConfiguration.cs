using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class PartyAgentCoverageConfiguration:IEntityTypeConfiguration<PartyAgentCoverage> {
 public void Configure(EntityTypeBuilder<PartyAgentCoverage> b) {
  b.ToTable("AgentCoverage","party",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AgentCoverageID);
  b.Property(e=>e.AgentCoverageID).HasColumnName("AgentCoverageID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.GovernorateID).HasColumnName("GovernorateID").HasColumnType("int").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AreaID).HasColumnName("AreaID").HasColumnType("int").ValueGeneratedNever();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").HasSentinel(true).IsRequired();
 }
}

