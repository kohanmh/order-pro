namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

public sealed record GetStoreProductAvailabilityQuery(Guid ProductId, Guid StoreId, Guid? VendorBranchId = null)
    : IQuery<StoreProductAvailabilityResponse>;
