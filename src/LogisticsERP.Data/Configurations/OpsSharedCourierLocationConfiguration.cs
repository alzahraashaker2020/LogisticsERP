using Microsoft.EntityFrameworkCore;using Microsoft.EntityFrameworkCore.Metadata.Builders;using LogisticsERP.Data.Entities;
namespace LogisticsERP.Data.Configurations;
public sealed class OpsSharedCourierLocationConfiguration:IEntityTypeConfiguration<OpsSharedCourierLocation>{public void Configure(EntityTypeBuilder<OpsSharedCourierLocation>b){b.HasNoKey();b.ToView("ApiSharedCourierLocation","ops");}}
