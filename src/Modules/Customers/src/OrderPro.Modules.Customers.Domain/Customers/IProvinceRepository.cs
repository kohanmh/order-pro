namespace OrderPro.Modules.Customers.Domain.Customers;

public interface IProvinceRepository
{
    Task<Province?> GetAsync(int id, CancellationToken cancellationToken = default);
    void Insert(Province province);
    void Delete(Province province);
}