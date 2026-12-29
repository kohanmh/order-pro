namespace OrderPro.Modules.Engagement.Domain.Discounts;

/// <summary>
/// Protective quote-size limits owned by Engagement. Callers must batch to these
/// bounds; they are not raised to hide oversized requests.
/// </summary>
public static class DiscountQuoteLimits
{
    public const int MaxAlternatives = 100;
    public const int MaxProposalsPerBatchWithBaseline = MaxAlternatives - 1;
    public const int MaxLinesPerCart = 500;
    public const int MaxCoupons = 20;
}
