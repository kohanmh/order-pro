using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetAssignedVendorIdsForStore;

public sealed record GetAssignedVendorIdsForStoreQuery(Guid StoreId)
    : IQuery<IReadOnlyList<Guid>>;
