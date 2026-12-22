using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class StorePostalGeographyReader(IDapperQueryExecutor<CustomersQueryModule> executor) : IStorePostalGeographyReader
{
    public async Task<int?> ResolveCityIdAsync(
        string? localityType,
        string? provinceName,
        string? localityName,
        CancellationToken cancellationToken = default)
    {
        if (!StorePostalCityMatcher.IsCityLocality(localityType))
        {
            return null;
        }

        IReadOnlyList<StorePostalCityMatcher.ProvinceRow> provinces = await executor.QueryAsync<StorePostalCityMatcher.ProvinceRow>(
            "Customers.PostalProvinces", "SELECT Id, Name FROM [customers].Provinces WHERE IsActive = 1;",
            null, cancellationToken);

        IReadOnlyList<StorePostalCityMatcher.CityRow> cities = await executor.QueryAsync<StorePostalCityMatcher.CityRow>(
            "Customers.PostalCities", "SELECT Id, ProvinceId, Name FROM [customers].Cities WHERE IsActive = 1;",
            null, cancellationToken);

        return StorePostalCityMatcher.MatchCityId(provinces, cities, provinceName, localityName);
    }
}
