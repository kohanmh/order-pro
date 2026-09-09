using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Domain.Provinces;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class ProvinceRepository(CustomersDbContext context) : IProvinceRepository
{
    public async Task<Province?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        await context.Provinces.FindAsync([id], cancellationToken);
    public void Insert(Province province) => context.Provinces.Add(province);
    public void Delete(Province province) => context.Provinces.Remove(province);

    public async Task<bool> HasProvincesInCountryAsync(int countryId, CancellationToken cancellationToken = default)
    {
        return await context.Provinces.AnyAsync(c => c.CountryId == countryId, cancellationToken);
    }
}