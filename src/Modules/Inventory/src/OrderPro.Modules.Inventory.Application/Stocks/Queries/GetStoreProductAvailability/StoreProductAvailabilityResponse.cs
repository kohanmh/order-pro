namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

public sealed record StoreProductAvailabilityResponse(
    Guid ProductId,
    Guid StoreId,
    decimal Available,
    int WarehouseCount,
    Guid? VendorBranchId = null);
