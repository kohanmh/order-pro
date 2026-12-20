using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;

internal sealed record StoreVendorListRow(
    Guid Id,
    Guid StoreId,
    string StoreName,
    Guid VendorId,
    Guid VendorBranchId);
