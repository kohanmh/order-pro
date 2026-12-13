using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Abstractions.Geography;

public interface IStoreAddressLookup
{
    Task<Result<string>> FindAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken);
}
