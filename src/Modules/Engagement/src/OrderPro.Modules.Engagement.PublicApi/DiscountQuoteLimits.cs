namespace OrderPro.Modules.Engagement.PublicApi;

/// <summary>
/// Public quote-size contract shared with Ordering. Values match Engagement domain limits.
/// </summary>
public static class DiscountQuoteLimits
{
    public const int MaxAlternatives = 100;
    public const int MaxProposalsPerBatchWithBaseline = MaxAlternatives - 1;
    public const int MaxLinesPerCart = 500;
    public const int MaxCoupons = 20;
}
