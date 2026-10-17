using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.SalesAi.Domain;

namespace OrderPro.Modules.SalesAi.Infrastructure.SalesAi.Configurations;

internal sealed class SalesDecisionConfiguration : IEntityTypeConfiguration<SalesDecision>
{
    public void Configure(EntityTypeBuilder<SalesDecision> builder)
    {
        builder.ToTable("DecisionLogs");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Kind).HasConversion<string>().HasMaxLength(24);
        builder.Property(item => item.Outcome).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Reason).HasMaxLength(400).IsRequired();
        builder.HasIndex(item => item.OccurredAtUtc);
    }
}
