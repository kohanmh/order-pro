using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class JourneyDefinitionConfiguration : IEntityTypeConfiguration<JourneyDefinition>
{
    public void Configure(EntityTypeBuilder<JourneyDefinition> builder)
    {
        builder.ToTable("Journeys");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.DefinitionJson).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(item => item.TriggerType).HasConversion<string>().HasMaxLength(32);
    }
}
