using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;

namespace OrderPro.Modules.Assistant.Application.Assistant;

public static class ProviderObservation
{
    public static string From(
        LlmCallTrace trace,
        Guid turnId,
        bool fallback,
        IReadOnlyList<LlmCallTrace>? rounds = null)
    {
        int retries = trace.Attempts > 0 ? trace.Attempts - 1 : 0;
        IReadOnlyList<LlmCallTrace> logicalRounds = rounds is { Count: > 0 }
            ? rounds
            : [trace];
        var payload = new
        {
            providerRequestId = trace.ProviderRequestId,
            model = trace.Model,
            tokenUsage = new
            {
                prompt = trace.PromptTokens,
                completion = trace.CompletionTokens,
                total = trace.TotalTokens
            },
            latencyMs = trace.DurationMilliseconds,
            retryCount = retries,
            timeout = trace.TimedOut,
            fallback,
            errorCode = trace.ErrorCode,
            traceId = turnId.ToString("D"),
            logicalRounds = logicalRounds.Count,
            physicalAttempts = logicalRounds.Sum(item => item.Attempts),
            rounds = logicalRounds.Select(item => new
            {
                attempts = item.Attempts,
                latencyMs = item.DurationMilliseconds,
                requestId = item.ProviderRequestId,
                model = item.Model,
                promptTokens = item.PromptTokens,
                completionTokens = item.CompletionTokens,
                totalTokens = item.TotalTokens,
                timeout = item.TimedOut,
                errorCode = item.ErrorCode
            })
        };
        return JsonSerializer.Serialize(payload);
    }
}
