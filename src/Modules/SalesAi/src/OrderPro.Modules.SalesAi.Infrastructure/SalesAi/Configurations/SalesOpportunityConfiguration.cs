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
        builder.Property(item => item.OpportunityType).HasConversion<string>().HasMaxLength(32);
        builder.Property(item => item.Title).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Reason).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.Score).HasPrecision(5, 4);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.MetadataJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.Source).HasMaxLength(64).IsRequired();
        builder.HasIndex(item => new { item.CustomerId, item.StoreId, item.Status });
    }
}
