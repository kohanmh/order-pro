namespace OrderPro.Modules.Customers.Domain.Customers;

public interface ICityRepository
{
    Task<City?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Insert(City city);
    void Delete(City city);
}