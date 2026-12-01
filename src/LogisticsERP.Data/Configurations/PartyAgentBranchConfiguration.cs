using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class PartyAgentBranchConfiguration:IEntityTypeConfiguration<PartyAgentBranch> {
 public void Configure(EntityTypeBuilder<PartyAgentBranch> b) {
  b.ToTable("AgentBranch","party",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AgentBranchID);
  b.Property(e=>e.AgentBranchID).HasColumnName("AgentBranchID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.BranchID).HasColumnName("BranchID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").HasSentinel(true).IsRequired();
 }
}

