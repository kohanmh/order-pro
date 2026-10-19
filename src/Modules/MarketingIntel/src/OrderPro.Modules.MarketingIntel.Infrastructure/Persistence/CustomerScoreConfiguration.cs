using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class CustomerScoreConfiguration : IEntityTypeConfiguration<CustomerScore>
{
    public void Configure(EntityTypeBuilder<CustomerScore> builder)
    {
        builder.ToTable("CustomerScores");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.ScoreName).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Label).HasMaxLength(64).IsRequired();
        builder.Property(item => item.Value).HasPrecision(18, 4);
        builder.HasIndex(item => new { item.UserId, item.ScoreName }).IsUnique();
    }
}
