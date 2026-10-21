using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Application.Abstractions.Llm;

public sealed record LlmChatMessage(
    string Role,
    string Content,
    string? ToolCallId = null,
    string? Name = null,
    IReadOnlyList<LlmToolCall>? ToolCalls = null);

public sealed record LlmToolCall(string Id, string Name, string ArgumentsJson);

public sealed record LlmCompletion(string? Content, IReadOnlyList<LlmToolCall> ToolCalls);

public interface IAssistantLlmClient
{
    bool IsConfigured { get; }

    Task<Result<LlmCompletion>> CompleteAsync(
        IReadOnlyList<LlmChatMessage> messages,
        IReadOnlyList<object> toolSchemas,
        TimeSpan timeout,
        CancellationToken cancellationToken);
}
