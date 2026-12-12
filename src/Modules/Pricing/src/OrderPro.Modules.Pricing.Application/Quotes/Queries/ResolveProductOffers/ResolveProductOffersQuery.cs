namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;

public sealed record ProductOfferLineRequest(Guid ProductId, int Quantity);

public sealed record ResolveProductOffersQuery(
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<ProductOfferLineRequest> Lines,
    Guid UserId,
    bool IsVisitorSession = false) : IQuery<ResolvedProductOffersResponse>;
