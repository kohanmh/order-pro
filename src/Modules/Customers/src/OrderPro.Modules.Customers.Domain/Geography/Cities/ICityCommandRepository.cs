namespace OrderPro.Modules.Customers.Domain.Provinces.Cities;

public interface ICityCommandRepository : IGenericCommandRepository<City, int>
{
    Task<IReadOnlySet<int>> GetExistingIdsAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken);
    Task<bool> HasCitiesInProvinceAsync(int provinceId, CancellationToken cancellationToken = default);
    Task<bool> IsDuplicateAsync(int id, string name, CancellationToken cancellationToken);
}
