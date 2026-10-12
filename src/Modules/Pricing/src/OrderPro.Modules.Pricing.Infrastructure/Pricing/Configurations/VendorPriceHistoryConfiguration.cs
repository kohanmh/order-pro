using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Infrastructure.Pricing.Configurations;

internal sealed class VendorPriceHistoryConfiguration : IEntityTypeConfiguration<VendorPriceHistory>
{
    public void Configure(EntityTypeBuilder<VendorPriceHistory> builder)
    {
        builder.ToTable("VendorPriceHistories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Price).HasPrecision(15, 2);
        builder.Property(x => x.UnitCost).HasPrecision(15, 2);
        builder.Property(x => x.ChangeKind).HasMaxLength(50).IsRequired();

        builder.HasIndex(x => new { x.VendorPriceId, x.ChangedAtUtc });
    }
}
