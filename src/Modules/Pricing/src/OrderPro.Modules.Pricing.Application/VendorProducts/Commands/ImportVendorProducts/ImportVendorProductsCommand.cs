using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ImportVendorProducts;

public sealed record ImportVendorProductsCommand(IReadOnlyList<ImportVendorProductItem> Items)
    : ICommand<ImportVendorProductsResult>;

public sealed record ImportVendorProductItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    Guid VendorBranchId,
    Guid ProductId,
    string? VendorSku = null,
    int? MinimumQuantity = null,
    bool IsActive = true);

public sealed record ImportVendorProductsResult(IReadOnlyList<ImportVendorProductItemResult> Results);

public sealed record ImportVendorProductItemResult(Guid Id, bool Succeeded, string? ErrorCode = null);

public static class ImportVendorProductActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
