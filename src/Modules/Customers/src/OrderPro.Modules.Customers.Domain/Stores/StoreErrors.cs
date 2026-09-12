using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Domain.Stores;

public static class StoreErrors
{
    public static Error NotFound(Guid storeId) =>
        Error.NotFound("Stores.NotFound", $"The store with the identifier {storeId} was not found");
}