using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Geography.Cities;

internal sealed class CityRepository(CustomersDbContext context) : ICityRepository
{
    public async Task<City?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        await context.Cities.FindAsync([id], cancellationToken);
    public void Insert(City city) => context.Cities.Add(city);
    public void Delete(City city) => context.Cities.Remove(city);
    public async Task<bool> HasCitiesInProvinceAsync(int provinceId, CancellationToken cancellationToken = default)
    {
        return await context.Cities.AnyAsync(c => c.ProvinceId == provinceId, cancellationToken);
    }
    public async Task<bool> IsDuplicateAsync(int id, string name, CancellationToken cancellationToken) =>
        await context.Cities.AnyAsync(c => c.Name == name && (id == 0 || c.Id != id), cancellationToken);

    public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken) =>
        context.Cities.AnyAsync(c => c.Id == id, cancellationToken);
}
