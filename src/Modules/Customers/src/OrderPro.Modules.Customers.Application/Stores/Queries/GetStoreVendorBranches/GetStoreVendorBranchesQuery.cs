using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;

public sealed record GetStoreVendorBranchesQuery(Guid StoreId, string SearchTerm = "") : IQuery<IReadOnlyList<StoreVendorBranchResponse>>;

public sealed record StoreVendorBranchResponse(
    Guid Id,
    Guid StoreId,
    Guid VendorId,
    Guid VendorBranchId,
    string VendorName,
    string VendorBranchName,
    string VendorBranchCode,
    string StoreBranchStatus);
