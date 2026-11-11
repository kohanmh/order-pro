using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OrderPro.Modules.Pricing.Domain.VendorPrices;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorPrices.Configurations;

internal sealed class VendorPriceConfiguration : IEntityTypeConfiguration<VendorPrice>
{
    public void Configure(EntityTypeBuilder<VendorPrice> builder)
    {
        builder.ToTable("VendorPrices");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Price).HasPrecision(15, 2);
        builder.Property(x => x.UnitCost).HasPrecision(15, 2);
        builder.Property(x => x.CreatedByUserId);
        builder.Ignore(x => x.ScopeKind);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasIndex(x => new { x.VendorProductId, x.CustomerId, x.StoreId, x.IsActive, x.ValidFromUtc });

        builder.HasOne(x => x.VendorProduct)
            .WithMany(x => x.Prices)
            .HasForeignKey(x => x.VendorProductId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
