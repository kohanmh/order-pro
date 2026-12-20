using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;

public interface IStoreAddressLookup
{
    Task<Result<string>> FindAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken);
}
