using OrderPro.Modules.Customers.Domain.Provinces;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Geography.Provinces;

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
    public async Task<bool> IsNameUniqueAsync(int countryId, int provinceId, string name, CancellationToken cancellationToken)
    {
        return !await context.Provinces.AnyAsync(r => (provinceId == 0 || r.Id != provinceId) && r.CountryId == countryId && r.Name == name, cancellationToken);
    }
    public async Task<bool> IsCodeUniqueAsync(int countryId, int provinceId, string code, CancellationToken cancellationToken)
    {
        return !await context.Provinces.AnyAsync(r => (provinceId == 0 || r.Id != provinceId) && r.CountryId == countryId && r.Code == code, cancellationToken);
    }
}
