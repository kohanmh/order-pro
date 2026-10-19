using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class JourneyRunConfiguration : IEntityTypeConfiguration<JourneyRun>
{
    public void Configure(EntityTypeBuilder<JourneyRun> builder)
    {
        builder.ToTable("JourneyRuns");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Step).HasMaxLength(64).IsRequired();
        builder.Property(item => item.ContextJson).HasMaxLength(4000).IsRequired();
        builder.HasIndex(item => new { item.JourneyId, item.UserId });
    }
}
