using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class ExperimentDefinitionConfiguration : IEntityTypeConfiguration<ExperimentDefinition>
{
    public void Configure(EntityTypeBuilder<ExperimentDefinition> builder)
    {
        builder.ToTable("Experiments");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(200).IsRequired();
        builder.Property(item => item.Hypothesis).HasMaxLength(500).IsRequired();
        builder.Property(item => item.Status).HasMaxLength(32).IsRequired();
        builder.Property(item => item.PrimaryMetric).HasMaxLength(80).IsRequired();
        builder.Property(item => item.GuardrailMetric).HasMaxLength(80).IsRequired();
    }
}
