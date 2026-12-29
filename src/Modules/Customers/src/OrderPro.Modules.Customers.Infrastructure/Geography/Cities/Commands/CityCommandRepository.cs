using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Geography.Cities.Commands;

internal sealed class CityCommandRepository(CommandRepositoryContext<CustomersDbContext> context) : GenericCommandRepository<City, int, CustomersDbContext>(context), ICityCommandRepository
{
    public async Task<IReadOnlySet<int>> GetExistingIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken)
    {
        List<int> existing = await ProjectAsync(city => ids.Contains(city.Id), city => city.Id, cancellationToken);
        return existing.ToHashSet();
    }

    public async Task<bool> HasCitiesInProvinceAsync(int provinceId, CancellationToken cancellationToken = default)
    {
        return await ExistsAsync(c => c.ProvinceId == provinceId, cancellationToken);
    }
    public async Task<bool> IsDuplicateAsync(int id, string name, CancellationToken cancellationToken) =>
        await ExistsAsync(c => c.Name == name && (id == 0 || c.Id != id), cancellationToken);
}
