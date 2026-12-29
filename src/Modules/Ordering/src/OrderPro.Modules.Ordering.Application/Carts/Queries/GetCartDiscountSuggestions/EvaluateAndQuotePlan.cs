using OrderPro.Modules.Inventory.PublicApi;
using OrderPro.Modules.Ordering.Application.Abstractions.Engagement;

namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

internal sealed record EvaluateAndQuotePlan(
    PricedCandidatesBuilt Priced,
    CandidateTarget[] Targets,
    CandidateSaving[] Preliminary,
    CandidateSaving[] Quoted,
    Candidate[] CurrentCandidates,
    int TargetBatchCount,
    long TargetBatchMs,
    int TargetQuoteLoadCount,
    long TargetRepricingMs,
    long CurrentPreviewMs,
    long TargetPreviewMs,
    long AlternativeQuoteMs,
    int DistinctAlternativeCount,
    InventoryAvailabilityLookup Stock,
    CheckoutDiscountQuote BaselineQuote,
    bool PartialQuoteFailure = false,
    long BaselineQuoteMs = 0,
    long ProposalQuoteMs = 0);
