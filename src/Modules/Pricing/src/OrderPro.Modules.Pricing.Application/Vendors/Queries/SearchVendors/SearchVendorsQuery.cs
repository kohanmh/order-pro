using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;

public sealed record SearchVendorsQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    Guid UserId) : IQuery<SearchVendorsResponse>;
