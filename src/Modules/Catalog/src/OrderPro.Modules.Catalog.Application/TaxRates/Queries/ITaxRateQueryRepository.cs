using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRate;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries;

internal interface ITaxRateQueryRepository : IQueryRepository
{
    Task<(int TotalCount, List<GetAdminTaxRatesQueryHandler.TaxRateRow> Items)> GetAdminTaxRatesAsync(string term, int page, int pageSize, CancellationToken cancellationToken);

    Task<GetAdminTaxRateQueryHandler.TaxRateRow?> GetAdminTaxRateAsync(Guid id, CancellationToken cancellationToken);

    Task<List<TaxRateResponse>> GetAllTaxRatesAsync(string? search, CancellationToken cancellationToken);
}
