namespace OrderPro.Modules.Assistant.Application.Abstractions.Safety;

public sealed record AssistantTurnMetric(
    Guid CorrelationId,
    long DurationMilliseconds,
    int ToolCount,
    int LlmRounds,
    int CartCalls,
    int CartCacheHits,
    int PricingCalls,
    int PricingCacheHits,
    int PackagingCalls,
    int PackagingCacheHits,
    int AvailabilityCalls,
    int AvailabilityCacheHits,
    int EstimatedTokensBeforeSummary,
    int EstimatedTokensAfterSummary,
    int CatalogCalls = 0,
    int CatalogResponseBytes = 0,
    IReadOnlyDictionary<string, long>? Stages = null);

public interface IAssistantTurnMetrics
{
    void Record(AssistantTurnMetric metric);
}
