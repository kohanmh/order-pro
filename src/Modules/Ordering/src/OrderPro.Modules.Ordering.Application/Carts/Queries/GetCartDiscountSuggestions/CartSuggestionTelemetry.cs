namespace OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

/// <summary>
/// Per-request counters recorded at the actual inventory, preview, and quote
/// call sites. Estimated batch formulas are not used as telemetry values.
/// </summary>
internal sealed class CartSuggestionTelemetry
{
    private static readonly AsyncLocal<CartSuggestionTelemetry?> CurrentValue = new();

    public static CartSuggestionTelemetry? Current => CurrentValue.Value;

    public int InventoryRequestCount;
    public int InventoryBatchCount;
    public int InventoryFailedCount;
    public int PricePreviewCallCount;
    public int PricePreviewBatchCount;
    public int BaselineQuoteCount;
    public int ProposedQuoteCount;
    public int DuplicateQuoteSkippedCount;
    public int SqlCommandCount;
    public int RawAlternativeCount;
    public int DistinctAlternativeCount;
    public int DuplicateAlternativeCount;
    public int AlternativeBatchCount;
    public int AlternativeBatchSize;
    public int SuccessfulBatchCount;
    public int FailedBatchCount;
    public int InventoryRejectedCount;
    public int CategoryRejectedCount;
    public int OfferRejectedCount;
    public int PriceRejectedCount;
    public int NoBenefitRejectedCount;
    public int FinalSuggestionCount;
    public int CartItemCount;
    public int ExistingProductCount;
    public int CandidateCount;
    public int CandidatePageCount;
    public int CandidateCountBeforeBranchFilter;
    public int CandidateCountAfterBranchFilter;
    public int CatalogFactsInputCount;
    public int CatalogFactsDistinctCount;
    public int CatalogFactsBatchCount;
    public int CatalogFactsMaxBatchSize;
    public int CatalogFactsReturnedCount;
    public int CatalogFactsMissingCount;
    public int PricingBatchCount;
    public int GeneratedTargetCount;
    public int DistinctTargetCount;
    public int QualifiedSuggestionCount;
    public int ReturnedSuggestionCount;
    public string? FailedStage;
    public string? DependencyErrorCode;
    public string? ResultStatus;
    public long CartLoadMs;
    public long AuthorizationMs;
    public long StoreScopeMs;
    public long AudienceMs;
    public long CandidateLoadMs;
    public long CandidateFilterMs;
    public long CatalogFactsMs;
    public long BranchOfferLookupMs;
    public long CategoryPermissionMs;
    public long OfferResolutionMs;
    public long TargetPlanningMs;
    public long BaseQuoteMs;
    public long CandidateQuotesMs;
    public long ResponseMappingMs;
    public long InventoryMs;
    public long CurrentPricingMs;
    public long TargetPricingMs;
    public long PricePreviewMs;
    public long BaselineQuoteMs;
    public long ProposalQuoteMs;
    public long AlternativeQuoteTotalMs;
    public long RankingMs;
    public long ResponseBuildMs;

    public static CartSuggestionTelemetry Begin()
    {
        var telemetry = new CartSuggestionTelemetry();
        CurrentValue.Value = telemetry;
        return telemetry;
    }

    public static void End() => CurrentValue.Value = null;

    public void AddInventoryLookup(int keyCount)
    {
        if (keyCount <= 0)
        {
            return;
        }

        Interlocked.Increment(ref InventoryRequestCount);
    }

    public void AddInventoryBatch() => Interlocked.Increment(ref InventoryBatchCount);

    public void AddInventoryFailed(int count) => Interlocked.Add(ref InventoryFailedCount, count);

    public void AddPricePreviewCall() => Interlocked.Increment(ref PricePreviewCallCount);

    public void AddPricePreviewBatch() => Interlocked.Increment(ref PricePreviewBatchCount);

    public void AddSqlCommand() => Interlocked.Increment(ref SqlCommandCount);
}
