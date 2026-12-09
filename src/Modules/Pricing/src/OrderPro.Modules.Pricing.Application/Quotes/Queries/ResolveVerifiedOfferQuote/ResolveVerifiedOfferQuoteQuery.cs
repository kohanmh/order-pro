namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

public sealed record ResolveVerifiedOfferQuoteQuery(
    Guid VendorProductId,
    int Quantity,
    Guid UserId,
    Guid? CustomerId,
    Guid? StoreId,
    DateTime? AtUtc,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null,
    Guid? ValidatedCartBranchId = null,
    bool IncludeDisplayPrice = true) : IQuery<VerifiedOfferQuoteResponse>;
