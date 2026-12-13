using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.CreateMyStore;

public sealed record CreateMyStoreResponse(Guid StoreId, IReadOnlyList<PricingCoverageMatch> Coverage);
