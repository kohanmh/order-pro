using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class ChannelDeliveryLogConfiguration : IEntityTypeConfiguration<ChannelDeliveryLog>
{
    public void Configure(EntityTypeBuilder<ChannelDeliveryLog> builder)
    {
        builder.ToTable("ChannelDeliveryLogs");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Channel).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Status).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.Provider).HasMaxLength(64).IsRequired();
        builder.Property(item => item.ExternalId).HasMaxLength(128).IsRequired();
        builder.Property(item => item.ErrorCode).HasMaxLength(64).IsRequired();
        builder.Property(item => item.PayloadJson).HasMaxLength(4000).IsRequired();
        builder.HasIndex(item => item.ExternalId);
    }
}
