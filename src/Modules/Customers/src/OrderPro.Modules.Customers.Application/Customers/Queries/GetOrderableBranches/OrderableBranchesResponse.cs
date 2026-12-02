namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

public sealed record OrderableBranchItem(Guid VendorBranchId, Guid VendorId);

public sealed record OrderableBranchesResponse(
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<Guid> VendorBranchIds,
    IReadOnlyList<OrderableBranchItem>? Branches = null);
