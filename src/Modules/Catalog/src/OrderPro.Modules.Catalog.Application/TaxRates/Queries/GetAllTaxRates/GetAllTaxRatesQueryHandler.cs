using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;

internal sealed class GetAllTaxRatesQueryHandler(ITaxRateQueryRepository repository)
    : IQueryHandler<GetAllTaxRatesQuery, IReadOnlyList<TaxRateResponse>>
{
    public async Task<Result<IReadOnlyList<TaxRateResponse>>> Handle(
        GetAllTaxRatesQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        List<TaxRateResponse> items = await repository.GetAllTaxRatesAsync(search, cancellationToken);

        return Result.Success<IReadOnlyList<TaxRateResponse>>(items);
    }
}
