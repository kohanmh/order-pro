using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;

public sealed record GetAdminStoreVendorBranchesQuery(
    int Page,
    int PageSize,
    string SearchTerm = "",
    Guid? StoreId = null,
    Guid? VendorId = null) : IQuery<PaginatedResult<AdminStoreVendorBranchResponse>>;

public sealed record AdminStoreVendorBranchResponse(
    Guid Id,
    Guid StoreId,
    string StoreName,
    Guid CustomerId,
    string CustomerName,
    Guid VendorId,
    Guid VendorBranchId,
    string VendorName,
    string VendorBranchName,
    string VendorBranchCode);
