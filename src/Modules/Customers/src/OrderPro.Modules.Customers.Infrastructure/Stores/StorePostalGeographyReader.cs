using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Application.Abstractions.Stores;
using OrderPro.Modules.Customers.Application.Stores;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Stores;

internal sealed class StorePostalGeographyReader(CustomersDbContext context) : IStorePostalGeographyReader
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

        StorePostalCityMatcher.ProvinceRow[] provinces = await context.Provinces
            .AsNoTracking()
            .Where(row => row.IsActive)
            .Select(row => new StorePostalCityMatcher.ProvinceRow(row.Id, row.Name))
            .ToArrayAsync(cancellationToken);

        StorePostalCityMatcher.CityRow[] cities = await context.Cities
            .AsNoTracking()
            .Where(row => row.IsActive)
            .Select(row => new StorePostalCityMatcher.CityRow(row.Id, row.ProvinceId, row.Name))
            .ToArrayAsync(cancellationToken);

        return StorePostalCityMatcher.MatchCityId(provinces, cities, provinceName, localityName);
    }
}