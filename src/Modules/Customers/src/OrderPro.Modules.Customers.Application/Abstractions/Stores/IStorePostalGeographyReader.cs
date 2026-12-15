namespace OrderPro.Modules.Customers.Application.Abstractions.Stores;

public interface IStorePostalGeographyReader
{
    Task<int?> ResolveCityIdAsync(
        string? localityType,
        string? provinceName,
        string? localityName,
        CancellationToken cancellationToken = default);
}