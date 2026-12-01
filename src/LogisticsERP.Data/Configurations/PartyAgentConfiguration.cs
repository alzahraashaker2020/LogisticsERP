using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class PartyAgentConfiguration:IEntityTypeConfiguration<PartyAgent> {
 public void Configure(EntityTypeBuilder<PartyAgent> b) {
  b.ToTable("Agent","party",t=>t.UseSqlOutputClause(false)); b.HasKey(e=>e.AgentID);
  b.Property(e=>e.AgentID).HasColumnName("AgentID").HasColumnType("bigint").ValueGeneratedOnAdd().IsRequired();
  b.Property(e=>e.CompanyID).HasColumnName("CompanyID").HasColumnType("bigint").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.AgentCode).HasColumnName("AgentCode").HasColumnType("nvarchar(30)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Name).HasColumnName("Name").HasColumnType("nvarchar(200)").ValueGeneratedNever().IsRequired();
  b.Property(e=>e.Mobile).HasColumnName("Mobile").HasColumnType("nvarchar(30)").ValueGeneratedNever();
  b.Property(e=>e.Email).HasColumnName("Email").HasColumnType("nvarchar(254)").ValueGeneratedNever();
  b.Property(e=>e.CommercialRegistrationNo).HasColumnName("CommercialRegistrationNo").HasColumnType("nvarchar(50)").ValueGeneratedNever();
  b.Property(e=>e.TaxNo).HasColumnName("TaxNo").HasColumnType("nvarchar(50)").ValueGeneratedNever();
  b.Property(e=>e.StatusCode).HasColumnName("StatusCode").HasColumnType("nvarchar(30)").HasDefaultValueSql("(N'ACTIVE')").IsRequired();
  b.Property(e=>e.IsActive).HasColumnName("IsActive").HasColumnType("bit").HasDefaultValueSql("((1))").HasSentinel(true).IsRequired();
  b.Property(e=>e.CreatedAt).HasColumnName("CreatedAt").HasColumnType("datetime2(0)").HasDefaultValueSql("(sysutcdatetime())").IsRequired();
 }
}

