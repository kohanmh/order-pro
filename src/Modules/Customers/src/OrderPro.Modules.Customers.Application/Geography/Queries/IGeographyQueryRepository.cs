using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities;

using CountryPageItem = OrderPro.Modules.Customers.Application.Geography.Countries.Queries.GetCountries.CountryResponse;
using ProvincePageItem = OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces.ProvinceResponse;

namespace OrderPro.Modules.Customers.Application.Geography.Queries;

internal interface IGeographyQueryRepository : IQueryRepository
{
    Task<(int TotalCount, IReadOnlyList<CountryPageItem> Items)> GetCountryPageAsync(
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<CityResponse> Items)> GetCityPageAsync(
        int? countryId,
        int? provinceId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<ProvincePageItem> Items)> GetProvincePageAsync(
        int? countryId,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
}
