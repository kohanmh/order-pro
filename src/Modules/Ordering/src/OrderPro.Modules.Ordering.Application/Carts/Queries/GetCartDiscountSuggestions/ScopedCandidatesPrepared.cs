using OrderPro.Modules.Ordering.Application.Abstractions.Customers;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record ScopedCandidatesPrepared(
    string[] Coupons,
    CustomerDiscountFacts Audience,
    DiscountProductCandidates CandidateResult,
    long CandidateMs,
    int CategoryRejectedCount,
    int OfferRejectedCount,
    Guid[] NewProductIds,
    IReadOnlyDictionary<Guid, ResolvedProductOffer> NewOffers,
    HashSet<Guid> ExistingProductIds,
    IReadOnlyList<CartDiscountSuggestionBlockedItemResponse> BlockedItems);
