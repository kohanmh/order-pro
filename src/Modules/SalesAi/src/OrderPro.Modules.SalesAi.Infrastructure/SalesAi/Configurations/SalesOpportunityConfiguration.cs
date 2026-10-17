using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.SalesAi.Configurations;

internal sealed class SalesOpportunityConfiguration : IEntityTypeConfiguration<SalesOpportunity>
{
    public void Configure(EntityTypeBuilder<SalesOpportunity> builder)
    {
        builder.ToTable("Opportunities");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Score).HasPrecision(18, 4);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
    }
}
