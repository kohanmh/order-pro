using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;

public sealed record GetAdminTaxRatesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<TaxRateAdminResponse>>;
