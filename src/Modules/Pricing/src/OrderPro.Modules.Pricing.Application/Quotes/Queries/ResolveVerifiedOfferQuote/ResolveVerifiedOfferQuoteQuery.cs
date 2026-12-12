namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

public sealed record ResolveVerifiedOfferQuoteQuery(
    Guid VendorProductId,
    int Quantity,
    Guid UserId,
    Guid? CustomerId,
    Guid? StoreId,
    DateTime? AtUtc,
    bool IsVisitorSession = false,
    Guid? ValidatedCartBranchId = null,
    bool IncludeDisplayPrice = true) : IQuery<VerifiedOfferQuoteResponse>;
