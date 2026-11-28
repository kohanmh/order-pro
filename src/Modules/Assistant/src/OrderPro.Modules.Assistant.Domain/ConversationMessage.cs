using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain;

public sealed class ConversationMessage
{
    private ConversationMessage()
    {
    }

    public Guid Id { get; private set; }
    public Guid ConversationId { get; private set; }
    public Guid? TurnId { get; private set; }
    public MessageRole Role { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public string? ToolCallId { get; private set; }
    public string? ToolName { get; private set; }
    public string? ToolArgumentsJson { get; private set; }
    public string? ToolResultJson { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ConversationMessage> Write(
        Guid conversationId,
        MessageRole role,
        string body,
        DateTime now,
        Guid? turnId = null)
    {
        string text = (body ?? string.Empty).Trim();
        if (conversationId == Guid.Empty || role == MessageRole.Tool || text.Length is 0 or > 8000)
        {
            return Result.Failure<ConversationMessage>(AssistantErrors.Invalid);
        }

        return new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            TurnId = turnId,
            Role = role,
            Body = text,
            CreatedAtUtc = now
        };
    }

    public static Result<ConversationMessage> WriteTool(
        Guid conversationId,
        Guid turnId,
        string toolCallId,
        string toolName,
        string argumentsJson,
        string resultJson,
        DateTime now)
    {
        string callId = (toolCallId ?? string.Empty).Trim();
        string name = (toolName ?? string.Empty).Trim();
        if (conversationId == Guid.Empty
            || turnId == Guid.Empty
            || callId.Length is 0 or > 128
            || name.Length is 0 or > 128)
        {
            return Result.Failure<ConversationMessage>(AssistantErrors.Invalid);
        }

        return new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            TurnId = turnId,
            Role = MessageRole.Tool,
            Body = PersistToolBody(resultJson),
            ToolCallId = callId,
            ToolName = name,
            ToolArgumentsJson = argumentsJson ?? "{}",
            ToolResultJson = resultJson ?? "{}",
            CreatedAtUtc = now
        };
    }

    private static string PersistToolBody(string? resultJson)
    {
        string text = (resultJson ?? "{}").Trim();
        if (text.Length == 0)
        {
            return "{}";
        }

        return text.Length <= 8000 ? text : text[..8000];
    }
}
