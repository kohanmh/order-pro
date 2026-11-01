using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

public sealed record ResolveVerifiedOfferQuoteQuery(
    Guid VendorProductId,
    int Quantity,
    string AccessToken,
    Guid? CustomerId,
    Guid? StoreId,
    DateTime? AtUtc,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null) : IQuery<VerifiedOfferQuoteResponse>;

public sealed record VerifiedOfferQuoteResponse(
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
    string VendorBranchName,
    string Currency,
    DateTime PricedAtUtc,
    DateTime ValidFromUtc,
    DateTime? ValidUntilUtc,
    int OfferMinimumQuantity,
    IReadOnlyList<Guid>? SupportedPaymentMethodIds,
    IReadOnlyList<Guid>? SupportedDeliveryMethodIds);
