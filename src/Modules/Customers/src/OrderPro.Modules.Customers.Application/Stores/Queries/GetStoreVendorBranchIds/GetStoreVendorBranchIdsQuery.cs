using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranchIds;

public sealed record GetStoreVendorBranchIdsQuery(Guid StoreId) : IQuery<IReadOnlyList<Guid>>;
