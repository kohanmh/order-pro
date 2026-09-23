using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;

public sealed record SearchVendorsQuery(
    string Term,
    int Limit = 20) : IQuery<IReadOnlyList<SearchVendorResponse>>;
