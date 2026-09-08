using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Customers;

internal sealed class ProvinceRepository(CustomersDbContext context) : IProvinceRepository
{
    public async Task<Province?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        await context.Provinces.FindAsync([id], cancellationToken);
    public void Insert(Province province) => context.Provinces.Add(province);
    public void Delete(Province province) => context.Provinces.Remove(province);
}