namespace OrderPro.Modules.Customers.Domain.Provinces.Cities;

public interface ICityRepository
{
    Task<City?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Insert(City city);
    void Delete(City city);
    Task<bool> HasCitiesInProvinceAsync(int provinceId, CancellationToken cancellationToken = default);
    Task<bool> IsDuplicateAsync(int id, string name, CancellationToken cancellationToken);
    Task<bool> ExistsAsync(int id, CancellationToken cancellationToken);
}