using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Provinces;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Geography.Provinces.Commands;

internal sealed class ProvinceCommandRepository(CustomersDbContext context) : GenericCommandRepository<Province, int, CustomersDbContext>(context), IProvinceCommandRepository
{

    public async Task<bool> HasProvincesInCountryAsync(int countryId, CancellationToken cancellationToken = default)
    {
        return await Entities.AnyAsync(c => c.CountryId == countryId, cancellationToken);
    }
    public async Task<bool> IsNameUniqueAsync(int countryId, int provinceId, string name, CancellationToken cancellationToken)
    {
        return !await Entities.AnyAsync(r => (provinceId == 0 || r.Id != provinceId) && r.CountryId == countryId && r.Name == name, cancellationToken);
    }
    public async Task<bool> IsCodeUniqueAsync(int countryId, int provinceId, string code, CancellationToken cancellationToken)
    {
        return !await Entities.AnyAsync(r => (provinceId == 0 || r.Id != provinceId) && r.CountryId == countryId && r.Code == code, cancellationToken);
    }
}
