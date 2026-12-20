using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;

internal sealed record MyStoreRow(
    Guid Id, string Name, string Address, string PostalCode, bool IsActive,
    decimal? Latitude, decimal? Longitude, string? InitialCoverage);
