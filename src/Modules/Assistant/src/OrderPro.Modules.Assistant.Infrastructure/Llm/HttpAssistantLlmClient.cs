using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Llm;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Infrastructure.Llm;

internal sealed class HttpAssistantLlmClient(
    HttpClient httpClient,
    IOptions<AssistantLlmOptions> options) : IAssistantLlmClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsConfigured
    {
        get
        {
            AssistantLlmOptions cfg = options.Value;
            bool authOk = string.Equals(cfg.AuthMode, "none", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cfg.AuthMode, "bearer", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(cfg.ApiKey);
            return !string.IsNullOrWhiteSpace(cfg.BaseUrl)
                && !string.IsNullOrWhiteSpace(cfg.Model)
                && authOk;
        }
    }

    public LlmCallTrace LastTrace { get; private set; } = new(0, 0, null);

    public async Task<Result<LlmCompletion>> CompleteAsync(
        IReadOnlyList<LlmChatMessage> messages,
        IReadOnlyList<object> toolSchemas,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            LastTrace = new LlmCallTrace(0, 0, null, ErrorCode: AssistantErrors.ProviderUnavailable.Code);
            return Result.Failure<LlmCompletion>(AssistantErrors.ProviderUnavailable);
        }

        AssistantLlmOptions cfg = options.Value;
        int attempts = Math.Clamp(cfg.MaxAttempts, 1, 4);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Error failure = AssistantErrors.ProviderUnavailable;
        int? status = null;
        int used = 0;
        bool timedOut = false;
        string? requestId = null;
        string? model = cfg.Model;
        int? promptTokens = null;
        int? completionTokens = null;
        int? totalTokens = null;
        for (int attempt = 1; attempt <= attempts; attempt++)
        {
            used = attempt;
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linked.CancelAfter(timeout <= TimeSpan.Zero ? TimeSpan.FromSeconds(cfg.TimeoutSeconds) : timeout);
            try
            {
                (int statusCode, string body, string? headerId) = await PostAsync(cfg, messages, toolSchemas, linked.Token);
                status = statusCode;
                Capture(body, headerId);
                if (statusCode is >= 200 and <= 299)
                {
                    Result<LlmCompletion> parsed = ReadCompletion(body);
                    LastTrace = Snapshot(parsed.IsFailure ? AssistantErrors.ProviderUnavailable.Code : null);
                    return parsed;
                }

                failure = statusCode == (int)System.Net.HttpStatusCode.TooManyRequests
                    ? Error.Problem("Assistant.ProviderRateLimited", "LLM provider returned HTTP 429")
                    : AssistantErrors.ProviderUnavailable;
                if (!CanRetry((System.Net.HttpStatusCode)statusCode) || attempt == attempts)
                {
                    break;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                failure = AssistantErrors.ProviderTimeout;
                status = 408;
                timedOut = true;
                if (attempt == attempts)
                {
                    break;
                }
            }

            await Task.Delay(Delay(cfg, attempt), cancellationToken);
        }

        LastTrace = Snapshot(failure.Code);
        return Result.Failure<LlmCompletion>(failure);

        void Capture(string body, string? headerId)
        {
            Usage usage = ReadUsage(body, headerId);
            if (!string.IsNullOrWhiteSpace(usage.RequestId))
            {
                requestId = usage.RequestId;
            }

            if (!string.IsNullOrWhiteSpace(usage.Model))
            {
                model = usage.Model;
            }

            promptTokens = usage.PromptTokens ?? promptTokens;
            completionTokens = usage.CompletionTokens ?? completionTokens;
            totalTokens = usage.TotalTokens ?? totalTokens;
        }

        LlmCallTrace Snapshot(string? errorCode) =>
            new(
                used,
                watch.ElapsedMilliseconds,
                status,
                requestId,
                model,
                promptTokens,
                completionTokens,
                totalTokens,
                timedOut,
                errorCode);
    }

    private async Task<(int Status, string Body, string? RequestId)> PostAsync(
        AssistantLlmOptions cfg,
        IReadOnlyList<LlmChatMessage> messages,
        IReadOnlyList<object> toolSchemas,
        CancellationToken cancellationToken)
    {
        var payload = new Dictionary<string, object?>
        {
            ["model"] = cfg.Model,
            ["temperature"] = cfg.Temperature,
            ["max_tokens"] = cfg.MaxOutputTokens,
            ["messages"] = messages.Select(MapMessage).ToArray()
        };
        if (toolSchemas.Count > 0)
        {
            payload["tools"] = toolSchemas;
            payload["tool_choice"] = "auto";
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };
        if (string.Equals(cfg.AuthMode, "bearer", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(cfg.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cfg.ApiKey);
        }

        using HttpResponseMessage response = await httpClient.SendAsync(request, cancellationToken);
        string? requestId = Header(response, "x-request-id") ?? Header(response, "request-id");
        return ((int)response.StatusCode, await response.Content.ReadAsStringAsync(cancellationToken), requestId);
    }

    private static Result<LlmCompletion> ReadCompletion(string body)
    {
        using var document = JsonDocument.Parse(body);
        if (!document.RootElement.TryGetProperty("choices", out JsonElement choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0)
        {
            return Result.Failure<LlmCompletion>(AssistantErrors.ProviderUnavailable);
        }

        JsonElement message = choices[0].GetProperty("message");
        string? content = message.TryGetProperty("content", out JsonElement contentNode)
            ? contentNode.GetString()
            : null;
        var toolCalls = new List<LlmToolCall>();
        if (message.TryGetProperty("tool_calls", out JsonElement toolNodes)
            && toolNodes.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement tool in toolNodes.EnumerateArray())
            {
                string? id = tool.TryGetProperty("id", out JsonElement idNode) ? idNode.GetString() : null;
                string? name = null;
                string args = "{}";
                if (tool.TryGetProperty("function", out JsonElement function))
                {
                    name = function.TryGetProperty("name", out JsonElement nameNode) ? nameNode.GetString() : null;
                    args = function.TryGetProperty("arguments", out JsonElement argsNode)
                        ? argsNode.GetString() ?? "{}"
                        : "{}";
                }

                if (!string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(name))
                {
                    toolCalls.Add(new LlmToolCall(id, name, args));
                }
            }
        }

        return AssistantDsmlToolCalls.Merge(content, toolCalls);
    }

    private static bool CanRetry(System.Net.HttpStatusCode status) =>
        status is System.Net.HttpStatusCode.InternalServerError
            or System.Net.HttpStatusCode.BadGateway
            or System.Net.HttpStatusCode.ServiceUnavailable
            or System.Net.HttpStatusCode.GatewayTimeout
            or System.Net.HttpStatusCode.TooManyRequests
            or System.Net.HttpStatusCode.RequestTimeout;

    private static TimeSpan Delay(AssistantLlmOptions cfg, int attempt)
    {
        int scale = 1 << Math.Clamp(attempt - 1, 0, 3);
        return TimeSpan.FromMilliseconds(Math.Clamp(cfg.RetryBaseDelayMilliseconds, 0, 2000) * scale);
    }

    private static object MapMessage(LlmChatMessage message)
    {
        if (string.Equals(message.Role, "tool", StringComparison.Ordinal))
        {
            return new
            {
                role = "tool",
                content = message.Content,
                tool_call_id = message.ToolCallId,
                name = message.Name
            };
        }

        if (message.ToolCalls is { Count: > 0 })
        {
            return new
            {
                role = message.Role,
                content = message.Content,
                tool_calls = message.ToolCalls.Select(call => new
                {
                    id = call.Id,
                    type = "function",
                    function = new { name = call.Name, arguments = call.ArgumentsJson }
                }).ToArray()
            };
        }

        return new { role = message.Role, content = message.Content };
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out IEnumerable<string>? values)
            ? values.FirstOrDefault()
            : null;

    private static Usage ReadUsage(string body, string? headerRequestId)
    {
        string? requestId = headerRequestId;
        string? model = null;
        int? prompt = null;
        int? completion = null;
        int? total = null;
        try
        {
            using var document = JsonDocument.Parse(body);
            JsonElement root = document.RootElement;
            if (string.IsNullOrWhiteSpace(requestId))
            {
                requestId = Text(root, "id");
            }

            model = Text(root, "model");
            if (root.TryGetProperty("usage", out JsonElement usage))
            {
                prompt = Number(usage, "prompt_tokens");
                completion = Number(usage, "completion_tokens");
                total = Number(usage, "total_tokens");
            }
        }
        catch (JsonException)
        {
            return new Usage(requestId, model, prompt, completion, total);
        }

        return new Usage(requestId, model, prompt, completion, total);
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement node) && node.ValueKind == JsonValueKind.String
            ? node.GetString()
            : null;

    private static int? Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement node) && node.TryGetInt32(out int value)
            ? value
            : null;

    private sealed record Usage(
        string? RequestId,
        string? Model,
        int? PromptTokens,
        int? CompletionTokens,
        int? TotalTokens);
}
