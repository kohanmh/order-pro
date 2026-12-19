using OrderPro.Modules.Customers.Domain.Countries;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Geography.Countries;

internal sealed class CountryRepository(CustomersDbContext context) : ICountryRepository
{
    public async Task<Country?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        await context.Countries.FindAsync([id], cancellationToken);
    public void Insert(Country country) => context.Countries.Add(country);
    public void Delete(Country country) => context.Countries.Remove(country);

    public async Task<bool> IsNameUniqueAsync(int countryId, string name, CancellationToken cancellationToken)
    {
        return !await context.Countries.AnyAsync(r => (countryId == 0 || r.Id != countryId) && r.Name == name, cancellationToken);
    }
    public async Task<bool> IsCodeUniqueAsync(int countryId, string code, CancellationToken cancellationToken)
    {
        return !await context.Countries.AnyAsync(r => (countryId == 0 || r.Id != countryId) && r.Code == code, cancellationToken);
    }
}
