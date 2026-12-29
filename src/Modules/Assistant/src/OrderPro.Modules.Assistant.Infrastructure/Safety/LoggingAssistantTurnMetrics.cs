using Microsoft.Extensions.Logging;
using OrderPro.Modules.Assistant.Application.Abstractions.Safety;

namespace OrderPro.Modules.Assistant.Infrastructure.Safety;

internal sealed class LoggingAssistantTurnMetrics(ILogger<LoggingAssistantTurnMetrics> logger) : IAssistantTurnMetrics
{
    public void Record(AssistantTurnMetric metric)
    {
        if (!logger.IsEnabled(LogLevel.Information))
        {
            return;
        }

        logger.LogInformation(
            "AssistantTurn correlationId={CorrelationId} durationMs={DurationMs} toolCount={ToolCount} llmRounds={LlmRounds} cartCalls={CartCalls} cartCacheHits={CartCacheHits} pricingCalls={PricingCalls} pricingCacheHits={PricingCacheHits} packagingCalls={PackagingCalls} packagingCacheHits={PackagingCacheHits} availabilityCalls={AvailabilityCalls} availabilityCacheHits={AvailabilityCacheHits} estimatedTokensBeforeSummary={EstimatedTokensBeforeSummary} estimatedTokensAfterSummary={EstimatedTokensAfterSummary} catalogCalls={CatalogCalls} catalogResponseBytes={CatalogResponseBytes} toolInputChars={ToolInputChars} toolOutputChars={ToolOutputChars} modelInputChars={ModelInputChars} modelOutputChars={ModelOutputChars}",
            metric.CorrelationId,
            metric.DurationMilliseconds,
            metric.ToolCount,
            metric.LlmRounds,
            metric.CartCalls,
            metric.CartCacheHits,
            metric.PricingCalls,
            metric.PricingCacheHits,
            metric.PackagingCalls,
            metric.PackagingCacheHits,
            metric.AvailabilityCalls,
            metric.AvailabilityCacheHits,
            metric.EstimatedTokensBeforeSummary,
            metric.EstimatedTokensAfterSummary,
            metric.CatalogCalls,
            metric.CatalogResponseBytes,
            metric.ToolInputChars,
            metric.ToolOutputChars,
            metric.ModelInputChars,
            metric.ModelOutputChars);
        if (metric.Stages is { Count: > 0 })
        {
            foreach ((string stage, long elapsed) in metric.Stages)
            {
                logger.LogInformation(
                    "AssistantTurnStage correlationId={CorrelationId} stage={Stage} durationMs={DurationMs}",
                    metric.CorrelationId,
                    stage,
                    elapsed);
            }
        }
    }
}
