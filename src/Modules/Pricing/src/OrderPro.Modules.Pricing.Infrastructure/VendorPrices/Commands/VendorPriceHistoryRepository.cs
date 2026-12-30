using OrderPro.Modules.Pricing.Domain.VendorPriceHistories;
using OrderPro.Modules.Pricing.Infrastructure.Database;
using OrderPro.BuildingBlocks.Infrastructure.Data;

namespace OrderPro.Modules.Pricing.Infrastructure.VendorPrices;

internal sealed class VendorPriceHistoryRepository(CommandRepositoryContext<PricingDbContext> context) : GenericCommandRepository<VendorPriceHistory, Guid, PricingDbContext>(context), IVendorPriceHistoryCommandRepository
{
}
