using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Customers.Domain.Countries;
using Microsoft.EntityFrameworkCore;
using OrderPro.Modules.Customers.Infrastructure.Database;

namespace OrderPro.Modules.Customers.Infrastructure.Geography.Countries.Commands;

internal sealed class CountryCommandRepository(CustomersDbContext context) : GenericCommandRepository<Country, int, CustomersDbContext>(context), ICountryCommandRepository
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
