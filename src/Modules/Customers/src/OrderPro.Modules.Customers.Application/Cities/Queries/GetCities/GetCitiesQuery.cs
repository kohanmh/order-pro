using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Cities.Queries.GetCities;

public sealed record GetCitiesQuery(
    int Page,
    int PageSize,
    int? CountryId,
    int? ProvinceId,
    string SearchTerm = "") : IQuery<PaginatedResult<CityResponse>>;
