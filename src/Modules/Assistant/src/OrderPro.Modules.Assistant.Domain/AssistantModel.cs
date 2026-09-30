using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain;

public static class AssistantErrors
{
    public static readonly Error Invalid = Error.Problem("Assistant.Invalid", "The assistant request is invalid");
    public static readonly Error NotFound = Error.NotFound("Assistant.NotFound", "The assistant record was not found");
    public static readonly Error CheckoutFailed = Error.Problem("Assistant.CheckoutFailed", "Ordering checkout did not accept the request");
}

public enum ConversationStatus
{
    Open = 1,
    Closed = 2
}

public enum MessageRole
{
    User = 1,
    Assistant = 2
}

public enum TurnStatus
{
    Queued = 1,
    Running = 2,
    Completed = 3,
    Failed = 4
}

public enum MemoryStatus
{
    Proposed = 1,
    Confirmed = 2
}

public sealed class Conversation
{
    private Conversation()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public ConversationStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<Conversation> Open(Guid userId, Guid? customerId, DateTime now)
    {
        if (userId == Guid.Empty)
        {
            return Result.Failure<Conversation>(AssistantErrors.Invalid);
        }

        return new Conversation
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CustomerId = customerId is null || customerId == Guid.Empty ? null : customerId,
            Status = ConversationStatus.Open,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public void Touch(DateTime now) => UpdatedAtUtc = now;

    public void Close(DateTime now)
    {
        Status = ConversationStatus.Closed;
        UpdatedAtUtc = now;
    }
}

public sealed class ConversationMessage
{
    private ConversationMessage()
    {
    }

    public Guid Id { get; private set; }
    public Guid ConversationId { get; private set; }
    public MessageRole Role { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ConversationMessage> Write(Guid conversationId, MessageRole role, string body, DateTime now)
    {
        string text = (body ?? string.Empty).Trim();
        if (conversationId == Guid.Empty || text.Length is 0 or > 8000)
        {
            return Result.Failure<ConversationMessage>(AssistantErrors.Invalid);
        }

        return new ConversationMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            Role = role,
            Body = text,
            CreatedAtUtc = now
        };
    }
}

public sealed class AgentTurn
{
    private AgentTurn()
    {
    }

    public Guid Id { get; private set; }
    public Guid ConversationId { get; private set; }
    public TurnStatus Status { get; private set; }
    public string UserText { get; private set; } = string.Empty;
    public string? AssistantText { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }

    public static Result<AgentTurn> Queue(Guid conversationId, string userText, DateTime now)
    {
        string text = (userText ?? string.Empty).Trim();
        if (conversationId == Guid.Empty || text.Length is 0 or > 8000)
        {
            return Result.Failure<AgentTurn>(AssistantErrors.Invalid);
        }

        return new AgentTurn
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            Status = TurnStatus.Queued,
            UserText = text,
            CreatedAtUtc = now
        };
    }

    public Result Complete(string assistantText, DateTime now)
    {
        if (Status is TurnStatus.Completed or TurnStatus.Failed)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        string text = (assistantText ?? string.Empty).Trim();
        if (text.Length is 0 or > 8000)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        Status = TurnStatus.Completed;
        AssistantText = text;
        CompletedAtUtc = now;
        return Result.Success();
    }
}

public sealed class CustomerMemory
{
    private CustomerMemory()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public MemoryStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<CustomerMemory> Propose(Guid userId, string content, DateTime now)
    {
        string text = (content ?? string.Empty).Trim();
        if (userId == Guid.Empty || text.Length is 0 or > 2000)
        {
            return Result.Failure<CustomerMemory>(AssistantErrors.Invalid);
        }

        return new CustomerMemory
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Content = text,
            Status = MemoryStatus.Proposed,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Confirm(DateTime now)
    {
        if (Status == MemoryStatus.Confirmed)
        {
            return Result.Success();
        }

        Status = MemoryStatus.Confirmed;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Update(string content, DateTime now)
    {
        string text = (content ?? string.Empty).Trim();
        if (text.Length is 0 or > 2000)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        Content = text;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}

public interface IAssistantRepository
{
    void AddConversation(Conversation conversation);
    Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken);
    Task<Conversation?> GetOpenConversationAsync(Guid userId, CancellationToken cancellationToken);
    void AddMessage(ConversationMessage message);
    void AddTurn(AgentTurn turn);
    Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken);
    void AddMemory(CustomerMemory memory);
    Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken);
    void RemoveMemory(CustomerMemory memory);
    Task<IReadOnlyList<Conversation>> ListConversationsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerMemory>> ListMemoriesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentTurn>> ListTurnsAsync(Guid? conversationId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConversationMessage>> ListMessagesAsync(Guid? conversationId, CancellationToken cancellationToken);
}
