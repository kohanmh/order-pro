using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;

internal sealed class GetAdminTaxRatesQueryHandler(ITaxRateQueryRepository repository)
    : IQueryHandler<GetAdminTaxRatesQuery, PaginatedResult<TaxRateAdminResponse>>
{
    public async Task<Result<PaginatedResult<TaxRateAdminResponse>>> Handle(
        GetAdminTaxRatesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        (int totalCount, List<TaxRateRow> rows) = await repository.GetAdminTaxRatesAsync(term, page, pageSize, cancellationToken);
        var items = rows.Select(x => new TaxRateAdminResponse(
            x.Id,
            x.Name,
            x.Percent,
            x.IsDefault,
            x.IsActive,
            Convert.ToBase64String(x.RowVersion))).ToList();

        return new PaginatedResult<TaxRateAdminResponse>(items, page, pageSize, totalCount);
    }

    internal sealed record TaxRateRow(
        Guid Id,
        string Name,
        decimal Percent,
        bool IsDefault,
        bool IsActive,
        byte[] RowVersion);
}
