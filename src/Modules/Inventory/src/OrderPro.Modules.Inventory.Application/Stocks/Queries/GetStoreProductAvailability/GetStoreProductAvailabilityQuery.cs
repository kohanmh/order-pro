using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

public sealed record StoreProductAvailabilityResponse(
    Guid ProductId,
    Guid StoreId,
    decimal Available,
    int WarehouseCount);

public sealed record GetStoreProductAvailabilityQuery(Guid ProductId, Guid StoreId, Guid? VendorBranchId = null)
    : IQuery<StoreProductAvailabilityResponse>;
