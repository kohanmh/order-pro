using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Persistence;

internal sealed class CustomerEventConfiguration : IEntityTypeConfiguration<CustomerEvent>
{
    public void Configure(EntityTypeBuilder<CustomerEvent> builder)
    {
        builder.ToTable("CustomerEvents");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Name).HasMaxLength(120).IsRequired();
        builder.Property(item => item.Source).HasConversion<string>().HasMaxLength(16);
        builder.Property(item => item.IdempotencyScope).HasMaxLength(128).IsRequired();
        builder.Property(item => item.SessionKey).HasMaxLength(40).IsRequired();
        builder.Property(item => item.PayloadJson).HasMaxLength(4000).IsRequired();
        builder.Property(item => item.EventKey).HasMaxLength(64);
        builder.HasIndex(item => item.OccurredAtUtc);
        builder.HasIndex(item => new { item.IdempotencyScope, item.EventKey })
            .IsUnique()
            .HasFilter("[EventKey] IS NOT NULL");
    }
}
