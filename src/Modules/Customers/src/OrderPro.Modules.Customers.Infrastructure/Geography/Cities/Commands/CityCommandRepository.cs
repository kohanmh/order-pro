using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Provinces.Cities;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Geography.Cities.Commands;

internal sealed class CityCommandRepository(CustomersDbContext context) : GenericCommandRepository<City, int, CustomersDbContext>(context), ICityCommandRepository
{
    public async Task<bool> HasCitiesInProvinceAsync(int provinceId, CancellationToken cancellationToken = default)
    {
        return await Entities.AnyAsync(c => c.ProvinceId == provinceId, cancellationToken);
    }
    public async Task<bool> IsDuplicateAsync(int id, string name, CancellationToken cancellationToken) =>
        await Entities.AnyAsync(c => c.Name == name && (id == 0 || c.Id != id), cancellationToken);
}
