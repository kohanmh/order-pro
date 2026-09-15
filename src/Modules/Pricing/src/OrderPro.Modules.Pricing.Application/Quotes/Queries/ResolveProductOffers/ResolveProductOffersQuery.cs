using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveVerifiedOfferQuote;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;

public sealed record ProductOfferLineRequest(Guid ProductId, int Quantity);

public sealed record ResolveProductOffersQuery(
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<ProductOfferLineRequest> Lines,
    string AccessToken) : IQuery<ResolvedProductOffersResponse>;

public sealed record ResolvedProductOfferResponse(
    Guid ProductId,
    int RequestedQuantity,
    VerifiedOfferQuoteResponse? Offer,
    string? SkipReason);

public sealed record ResolvedProductOffersResponse(IReadOnlyList<ResolvedProductOfferResponse> Items);
