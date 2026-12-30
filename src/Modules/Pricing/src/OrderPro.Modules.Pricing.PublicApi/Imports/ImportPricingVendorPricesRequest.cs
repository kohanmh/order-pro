namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record ImportPricingVendorPricesRequest(
    IReadOnlyList<ImportPricingVendorPriceItem> Items);

public sealed record ImportPricingVendorPriceItem(
    Guid Id,
    int Action,
    string IdempotencyKey,
    Guid VendorProductId,
    Guid? CustomerId = null,
    Guid? StoreId = null,
    int MinimumQuantity = 1,
    decimal Price = 0,
    decimal UnitCost = 0,
    DateTime ValidFromUtc = default,
    DateTime? ValidUntilUtc = null,
    bool IsActive = true,
    Guid? CreatedByUserId = null);

public static class PricingVendorPriceImportActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
