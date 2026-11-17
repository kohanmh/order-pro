using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPriceHistory;

public sealed record GetAdminVendorPriceHistoryQuery(Guid VendorPriceId)
    : IQuery<IReadOnlyList<VendorPriceHistoryResponse>>;
