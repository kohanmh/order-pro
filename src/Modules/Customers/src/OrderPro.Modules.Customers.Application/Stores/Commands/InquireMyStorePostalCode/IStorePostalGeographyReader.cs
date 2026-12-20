namespace OrderPro.Modules.Customers.Application.Stores.Commands.InquireMyStorePostalCode;

public interface IStorePostalGeographyReader
{
    Task<int?> ResolveCityIdAsync(
        string? localityType,
        string? provinceName,
        string? localityName,
        CancellationToken cancellationToken = default);
}
