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

    public async Task<Result<LlmCompletion>> CompleteAsync(
        IReadOnlyList<LlmChatMessage> messages,
        IReadOnlyList<object> toolSchemas,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (!IsConfigured)
        {
            return Result.Failure<LlmCompletion>(AssistantErrors.ProviderUnavailable);
        }

        AssistantLlmOptions cfg = options.Value;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(timeout <= TimeSpan.Zero ? TimeSpan.FromSeconds(cfg.TimeoutSeconds) : timeout);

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

        try
        {
            using HttpResponseMessage response = await httpClient.SendAsync(request, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                return Result.Failure<LlmCompletion>(AssistantErrors.ProviderUnavailable);
            }

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(linked.Token));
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
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            return Result.Failure<LlmCompletion>(AssistantErrors.ProviderTimeout);
        }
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
}
