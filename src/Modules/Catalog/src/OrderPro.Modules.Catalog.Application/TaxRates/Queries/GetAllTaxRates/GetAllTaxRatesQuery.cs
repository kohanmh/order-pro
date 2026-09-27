using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;

public sealed record GetAllTaxRatesQuery() : IQuery<IReadOnlyList<TaxRateResponse>>;

public sealed record TaxRateResponse(
    Guid Id,
    string Name,
    decimal Percent);