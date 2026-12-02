namespace OrderPro.Modules.Customers.Application.Customers.Queries.GetOrderableBranches;

public sealed record OrderableBranchesResponse(Guid CustomerId, Guid StoreId, IReadOnlyList<Guid> VendorBranchIds);
