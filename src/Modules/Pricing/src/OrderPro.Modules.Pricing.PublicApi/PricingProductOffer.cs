namespace OrderPro.Modules.Pricing.PublicApi;

public sealed record PricingProductOfferLine(Guid ProductId, int Quantity);

public sealed record PricingVerifiedOfferRequest(Guid VendorProductId, int Quantity);

public sealed record PricingVerifiedOffer(
    Guid VendorProductId,
    Guid ProductId,
    Guid VendorId,
    Guid VendorBranchId,
    Guid PriceId,
    decimal SellPrice,
    decimal UnitCost,
    string PricingSource,
    string PricingReference,
    string VendorName,
    string Currency,
    DateTime PricedAtUtc,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    int? OfferMinimumQuantity,
    IReadOnlyList<Guid>? SupportedPaymentMethodIds,
    IReadOnlyList<Guid>? SupportedDeliveryMethodIds);

public sealed record PricingResolvedProductOffer(
    Guid ProductId,
    int RequestedQuantity,
    PricingVerifiedOffer? Offer,
    string? SkipReason);
