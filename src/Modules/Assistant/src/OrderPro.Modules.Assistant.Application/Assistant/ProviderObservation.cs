using System.Text.Json;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;

namespace OrderPro.Modules.Assistant.Application.Assistant;

public static class ProviderObservation
{
    public static string From(LlmCallTrace trace, Guid turnId, bool fallback)
    {
        int retries = trace.Attempts > 0 ? trace.Attempts - 1 : 0;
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
            traceId = turnId.ToString("D")
        };
        return JsonSerializer.Serialize(payload);
    }
}
