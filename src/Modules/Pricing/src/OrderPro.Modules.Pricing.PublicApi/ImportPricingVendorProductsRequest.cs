namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record ImportPricingVendorProductsRequest(
    IReadOnlyList<ImportPricingVendorProductItem> Items);

public sealed record ImportPricingVendorProductItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    Guid VendorBranchId,
    Guid ProductId,
    string? VendorSku = null,
    int? MinimumQuantity = null,
    bool IsActive = true);

public static class PricingVendorProductImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
