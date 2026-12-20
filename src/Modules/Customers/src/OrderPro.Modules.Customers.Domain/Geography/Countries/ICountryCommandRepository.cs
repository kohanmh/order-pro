using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Countries;

public interface ICountryCommandRepository : IGenericCommandRepository<Country, int>
{
    Task<bool> IsNameUniqueAsync(int countryId, string name, CancellationToken cancellationToken);
    Task<bool> IsCodeUniqueAsync(int countryId, string code, CancellationToken cancellationToken);
}
