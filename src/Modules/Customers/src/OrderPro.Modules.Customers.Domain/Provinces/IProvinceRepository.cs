namespace OrderPro.Modules.Customers.Domain.Provinces;

public interface IProvinceRepository
{
    Task<Province?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Insert(Province province);
    void Delete(Province province);
    Task<bool> HasProvincesInCountryAsync(int countryId, CancellationToken cancellationToken = default);
}