using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductAvailability;

namespace OrderPro.Modules.Inventory.Application.Stocks.Queries.GetStoreProductsAvailability;

public sealed record GetStoreProductsAvailabilityQuery(
    Guid StoreId,
    IReadOnlyList<Guid> ProductIds,
    Guid? VendorBranchId = null,
    bool ForReservation = false)
    : IQuery<IReadOnlyList<StoreProductAvailabilityResponse>>;
