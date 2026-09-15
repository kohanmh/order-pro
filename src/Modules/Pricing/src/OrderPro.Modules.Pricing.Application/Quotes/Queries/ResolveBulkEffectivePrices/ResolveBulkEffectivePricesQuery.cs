using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveBulkEffectivePrices;

public sealed record ResolveEffectivePriceItem(
    Guid VendorProductId,
    int Quantity,
    Guid? CustomerId,
    Guid? StoreId,
    DateTime? AtUtc);

public sealed record ResolveBulkEffectivePricesQuery(
    IReadOnlyList<ResolveEffectivePriceItem> Items,
    string AccessToken) : IQuery<BulkEffectivePriceResponse>;

public sealed record EffectivePriceResponse(
    Guid VendorProductId,
    decimal SellPrice,
    decimal UnitCost,
    string Source,
    Guid? PriceId,
    int AppliedMinimumQuantity,
    DateTime? ValidFromUtc,
    DateTime? ValidUntilUtc);

public sealed record BulkEffectivePriceResponse(IReadOnlyList<EffectivePriceResponse> Items);
