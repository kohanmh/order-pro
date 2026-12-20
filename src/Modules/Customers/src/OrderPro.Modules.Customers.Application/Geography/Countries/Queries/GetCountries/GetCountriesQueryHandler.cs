using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Geography.Queries;

namespace OrderPro.Modules.Customers.Application.Geography.Countries.Queries.GetCountries;

internal sealed class GetCountriesQueryHandler(IGeographyQueryRepository repository)
    : IQueryHandler<GetCountriesQuery, PaginatedResult<CountryResponse>>
{
    public async Task<Result<PaginatedResult<CountryResponse>>> Handle(
        GetCountriesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<CountryResponse> items) = await repository.GetCountryPageAsync(term, page, pageSize, cancellationToken);

        return new PaginatedResult<CountryResponse>([.. items], page, pageSize, totalCount);
    }
}
