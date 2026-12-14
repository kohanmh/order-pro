namespace OrderPro.Modules.Assistant.Application.Assistant;

/// <summary>
/// Configurable suggestion rank weights. Values are relative; they are normalized to sum to 1 at score time.
/// Defaults match the product brief: relevance 30, store history 25, neighbourhood 15, discount 15, repurchase 10, global 5.
/// </summary>
public sealed class AssistantSuggestionRankWeights
{
    public double Relevance { get; init; } = 0.30;
    public double StoreHistory { get; init; } = 0.25;
    public double Neighbourhood { get; init; } = 0.15;
    public double RealDiscount { get; init; } = 0.15;
    public double RepurchaseLikelihood { get; init; } = 0.10;
    public double GlobalPopularity { get; init; } = 0.05;

    public static AssistantSuggestionRankWeights Default { get; } = new();

    public AssistantSuggestionRankWeights Normalized()
    {
        double sum = Math.Max(
            1e-9,
            Math.Max(0, Relevance)
            + Math.Max(0, StoreHistory)
            + Math.Max(0, Neighbourhood)
            + Math.Max(0, RealDiscount)
            + Math.Max(0, RepurchaseLikelihood)
            + Math.Max(0, GlobalPopularity));
        return new AssistantSuggestionRankWeights
        {
            Relevance = Math.Max(0, Relevance) / sum,
            StoreHistory = Math.Max(0, StoreHistory) / sum,
            Neighbourhood = Math.Max(0, Neighbourhood) / sum,
            RealDiscount = Math.Max(0, RealDiscount) / sum,
            RepurchaseLikelihood = Math.Max(0, RepurchaseLikelihood) / sum,
            GlobalPopularity = Math.Max(0, GlobalPopularity) / sum
        };
    }
}
