using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;

public sealed record ResolvedProductOfferResponse(
    Guid ProductId,
    int RequestedQuantity,
    VerifiedOfferQuoteResponse? Offer,
    string? SkipReason);

public sealed record ResolvedProductOffersResponse(IReadOnlyList<ResolvedProductOfferResponse> Items);
