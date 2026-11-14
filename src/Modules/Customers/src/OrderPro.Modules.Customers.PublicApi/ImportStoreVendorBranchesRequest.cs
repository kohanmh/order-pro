namespace OrderPro.Modules.Customers.PublicApi;

public sealed record ImportStoreVendorBranchesRequest(
    IReadOnlyList<ImportCustomersStoreVendorBranchItem> Items);

public sealed record ImportCustomersStoreVendorBranchItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    Guid StoreId,
    Guid VendorId,
    Guid VendorBranchId);

public static class StoreVendorBranchImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
