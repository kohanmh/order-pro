using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Countries;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Geography.Countries;

internal sealed class CountryRepository(CustomersDbContext context) : GenericRepository<Country, int, CustomersDbContext>(context), ICountryRepository
{

    public async Task<bool> IsNameUniqueAsync(int countryId, string name, CancellationToken cancellationToken)
    {
        return !await Entities.AnyAsync(r => (countryId == 0 || r.Id != countryId) && r.Name == name, cancellationToken);
    }
    public async Task<bool> IsCodeUniqueAsync(int countryId, string code, CancellationToken cancellationToken)
    {
        return !await Entities.AnyAsync(r => (countryId == 0 || r.Id != countryId) && r.Code == code, cancellationToken);
    }
}
