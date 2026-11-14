using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.VendorPrices.Commands.ImportVendorPrices;

public sealed record ImportVendorPricesCommand(IReadOnlyList<ImportVendorPriceItem> Items)
    : ICommand<ImportVendorPricesResult>;

public sealed record ImportVendorPriceItem(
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

public sealed record ImportVendorPricesResult(IReadOnlyList<ImportVendorPriceItemResult> Results);

public sealed record ImportVendorPriceItemResult(Guid Id, bool Succeeded, string? ErrorCode = null);

public static class ImportVendorPriceActions
{
    public const int Upsert = 1;
    public const int Update = 2;
    public const int Archive = 3;
}
