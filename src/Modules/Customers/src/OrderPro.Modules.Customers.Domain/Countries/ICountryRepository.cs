namespace OrderPro.Modules.Customers.Domain.Countries;

public interface ICountryRepository
{
    Task<Country?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Insert(Country country);
    void Delete(Country country);
}