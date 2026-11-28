using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorPrices;

internal sealed class VendorPriceHistoryRepository(PricingDbContext context) : IVendorPriceHistoryRepository
{
    public void Insert(VendorPriceHistory history) => context.VendorPriceHistories.Add(history);
}
