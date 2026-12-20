using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Provinces;

public interface IProvinceCommandRepository : IGenericCommandRepository<Province, int>
{
    Task<bool> HasProvincesInCountryAsync(int countryId, CancellationToken cancellationToken = default);
    Task<bool> IsNameUniqueAsync(int countryId, int provinceId, string name, CancellationToken cancellationToken);
    Task<bool> IsCodeUniqueAsync(int countryId, int provinceId, string code, CancellationToken cancellationToken);
}
