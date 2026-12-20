using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Geography.Queries;

namespace OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities;

internal sealed class GetCitiesQueryHandler(IGeographyQueryRepository repository)
    : IQueryHandler<GetCitiesQuery, PaginatedResult<CityResponse>>
{
    public async Task<Result<PaginatedResult<CityResponse>>> Handle(
        GetCitiesQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm);

        (int totalCount, IReadOnlyList<CityResponse> items) = await repository.GetCityPageAsync(request.CountryId, request.ProvinceId, term, page, pageSize, cancellationToken);

        return new PaginatedResult<CityResponse>([.. items], page, pageSize, totalCount);
    }
}
