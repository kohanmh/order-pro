using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

public sealed record GetOrderableBranchesQuery(Guid UserId, Guid CustomerId, Guid StoreId)
    : IQuery<OrderableBranchesResponse>;

public sealed record OrderableBranchesResponse(Guid CustomerId, Guid StoreId, IReadOnlyList<Guid> VendorBranchIds);
