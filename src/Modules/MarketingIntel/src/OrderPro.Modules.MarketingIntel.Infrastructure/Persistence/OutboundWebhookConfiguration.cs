using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class OutboundWebhookConfiguration : IEntityTypeConfiguration<OutboundWebhook>
{
    public void Configure(EntityTypeBuilder<OutboundWebhook> builder)
    {
        builder.ToTable("OutboundWebhooks");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(120).IsRequired();
        builder.Property(item => item.Url).HasMaxLength(500).IsRequired();
        builder.Property(item => item.Secret).HasMaxLength(128).IsRequired();
        builder.Property(item => item.EventsJson).HasMaxLength(2000).IsRequired();
    }
}
