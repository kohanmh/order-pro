using OrderPro.Modules.Customers.Domain.Countries;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class CountryRepository(CustomersDbContext context) : ICountryRepository
{
    public async Task<Country?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        await context.Countries.FindAsync([id], cancellationToken);
    public void Insert(Country country) => context.Countries.Add(country);
    public void Delete(Country country) => context.Countries.Remove(country);
}