using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.ImportStoreVendorBranches;

public sealed record ImportStoreVendorBranchesCommand(
    IReadOnlyList<ImportStoreVendorBranchItem> Items) : ICommand<ImportStoreVendorBranchesResult>;

public sealed record ImportStoreVendorBranchItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    Guid StoreId,
    Guid VendorId,
    Guid VendorBranchId);

public sealed record ImportStoreVendorBranchesResult(
    IReadOnlyList<ImportStoreVendorBranchItemResult> Results);

public sealed record ImportStoreVendorBranchItemResult(
    Guid Id,
    bool Succeeded,
    string? ErrorCode = null);

public static class ImportStoreVendorBranchActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
