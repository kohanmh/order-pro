using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Countries.Queries.GetCountries;

public sealed record GetCountriesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "") : IQuery<PaginatedResult<CountryResponse>>;
