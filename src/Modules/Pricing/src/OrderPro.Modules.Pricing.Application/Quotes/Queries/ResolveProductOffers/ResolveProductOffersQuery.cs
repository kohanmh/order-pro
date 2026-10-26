using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Pricing.Application.Quotes.Queries.ResolveProductOffers;

public sealed record ProductOfferLineRequest(Guid ProductId, int Quantity);

public sealed record ResolveProductOffersQuery(
    Guid CustomerId,
    Guid StoreId,
    IReadOnlyList<ProductOfferLineRequest> Lines,
    string AccessToken) : IQuery<ResolvedProductOffersResponse>;

