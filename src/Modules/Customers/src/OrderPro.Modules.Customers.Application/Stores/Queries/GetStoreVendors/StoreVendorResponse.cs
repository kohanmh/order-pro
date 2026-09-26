namespace OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendors;

public sealed record StoreVendorResponse(
    Guid Id,
    Guid StoreId,
    string StoreName,
    Guid VendorId,
    string VendorName,
    Guid VendorBranchId,
    string VendorBranchName);