using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsCourierLocationConfiguration:IEntityTypeConfiguration<OpsCourierLocation>{public void Configure(EntityTypeBuilder<OpsCourierLocation>b){b.ToTable("CourierLocation","ops");b.HasKey(x=>x.UserID);b.Property(x=>x.UserID).ValueGeneratedNever();b.Property(x=>x.RowVersion).IsRowVersion();}}
