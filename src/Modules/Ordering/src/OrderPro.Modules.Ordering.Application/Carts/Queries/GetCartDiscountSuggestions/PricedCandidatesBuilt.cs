using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Pricing;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record PricedCandidatesBuilt(
    ScopedCandidatesPrepared Scoped,
    Dictionary<VerifiedQuoteRequest, VerifiedQuote> CurrentQuotes,
    Candidate[] Candidates,
    long CurrentQuoteMs,
    long CurrentFallbackMs,
    long NewCandidateMs,
    InventoryAvailabilityLookup Stock,
    int InventoryBatchCount,
    long InventoryMs,
    IReadOnlyList<CartDiscountSuggestionBlockedItemResponse> BlockedItems,
    CurrentCartItem[] EligibleItems);
