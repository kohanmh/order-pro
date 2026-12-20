using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Provinces.Cities;

public interface ICityRepository : ICommandRepository<City, int>
{
    Task<bool> HasCitiesInProvinceAsync(int provinceId, CancellationToken cancellationToken = default);
    Task<bool> IsDuplicateAsync(int id, string name, CancellationToken cancellationToken);
}
