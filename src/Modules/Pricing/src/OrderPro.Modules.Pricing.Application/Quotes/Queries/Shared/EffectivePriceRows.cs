
namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.Shared;

internal sealed record EffectivePriceRow(
    Guid Id,
    Guid VendorProductId,
    decimal Price,
    decimal UnitCost,
    int MinimumQuantity,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc);

internal sealed record EffectivePriceRequest(Guid VendorProductId, int Quantity);

internal sealed record EffectivePriceMatch(
    Guid VendorProductId,
    int Quantity,
    Guid Id,
    decimal Price,
    decimal UnitCost,
    int MinimumQuantity,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc);
