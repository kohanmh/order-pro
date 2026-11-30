using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuotes;

public sealed record VerifiedOfferRequest(Guid VendorProductId, int Quantity);

public sealed record VerifiedOfferResult(int Quantity, VerifiedOfferQuoteResponse Quote);

public sealed record VerifiedOfferQuotesResponse(IReadOnlyList<VerifiedOfferResult> Items);

public sealed record ResolveVerifiedOfferQuotesQuery(
    IReadOnlyList<VerifiedOfferRequest> Items,
    string AccessToken,
    Guid CustomerId,
    Guid StoreId,
    DateTime? AtUtc,
    Guid? VisitorVendorBranchId = null,
    IReadOnlySet<Guid>? VisitorProductIds = null)
    : IQuery<VerifiedOfferQuotesResponse>;
