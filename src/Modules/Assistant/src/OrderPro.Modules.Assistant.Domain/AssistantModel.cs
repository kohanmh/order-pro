using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain;

public static class AssistantErrors
{
    public static readonly Error Invalid = Error.Problem("Assistant.Invalid", "The assistant request is invalid");
    public static readonly Error NotFound = Error.NotFound("Assistant.NotFound", "The assistant record was not found");
    public static readonly Error CheckoutFailed = Error.Problem("Assistant.CheckoutFailed", "Ordering checkout did not accept the request");
    public static readonly Error ProviderUnavailable = Error.Failure("Assistant.ProviderUnavailable", "LLM provider is not configured");
    public static readonly Error ProviderTimeout = Error.Failure("Assistant.ProviderTimeout", "LLM provider timed out");
    public static readonly Error ConversationBusy = Error.Conflict("Assistant.ConversationBusy", "Conversation is busy processing another turn");
    public static readonly Error LeaseLost = Error.Conflict("Assistant.LeaseLost", "Conversation lease was lost");
    public static readonly Error IdempotencyConflict = Error.Conflict("Assistant.IdempotencyConflict", "Idempotency key was reused with a different message");
    public static readonly Error RateLimited = Error.Problem("Assistant.RateLimited", "Assistant rate limit exceeded");
    public static readonly Error ScopeMismatch = Error.Problem("Assistant.ScopeMismatch", "Conversation scope does not match the request");
    public static readonly Error UnknownTool = Error.Problem("Assistant.UnknownTool", "Unknown assistant tool");
    public static readonly Error ToolDenied = Error.Problem("Assistant.ToolDenied", "Tool call was denied for this scope");
    public static readonly Error PreviewInvalid = Error.Problem("Assistant.PreviewInvalid", "Checkout preview token is invalid or expired");
    public static readonly Error Forbidden = Error.Problem("Assistant.Forbidden", "Assistant admin permission is required");
    public static readonly Error Disabled = Error.Problem("Assistant.Disabled", "The sales assistant is disabled");
    public static readonly Error MemoryConfirmationConflict = Error.Conflict(
        "Assistant.MemoryConfirmationConflict",
        "This preference changed after it was shown; review the new value and confirm again");
}

public enum ConversationStatus
{
    Open = 1,
    Closed = 2
}

public enum MessageRole
{
    User = 1,
    Assistant = 2,
    Tool = 3
}

public enum TurnStatus
{
    Queued = 1,
    Running = 2,
    Completed = 3,
    Failed = 4
}

public enum BusinessActionStatus
{
    None = 0,
    Succeeded = 1,
    Failed = 2
}

public enum MemoryStatus
{
    Proposed = 1,
    Confirmed = 2,
    Rejected = 3
}

public enum MemoryCategory
{
    OrderSchedule = 1,
    PreferredBrand = 2,
    AvoidedBrand = 3,
    PreferredProduct = 4,
    Packaging = 5,
    Delivery = 6
}

public sealed class Conversation
{
    public static readonly Guid UnassignedStoreId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private Conversation()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid StoreId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public ConversationStatus Status { get; private set; }
    public string? Summary { get; private set; }
    public Guid? SummaryThroughMessageId { get; private set; }
    public Guid? ProcessingToken { get; private set; }
    public DateTime? ProcessingStartedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<Conversation> Open(Guid userId, Guid customerId, Guid storeId, DateTime now)
    {
        if (userId == Guid.Empty || customerId == Guid.Empty || storeId == Guid.Empty)
        {
            return Result.Failure<Conversation>(AssistantErrors.Invalid);
        }

        return new Conversation
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CustomerId = customerId,
            StoreId = storeId,
            Title = string.Empty,
            Status = ConversationStatus.Open,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result EnsureScope(Guid userId, Guid customerId, Guid storeId)
    {
        if (UserId != userId || CustomerId != customerId)
        {
            return Result.Failure(AssistantErrors.ScopeMismatch);
        }

        // Rows created before StoreId existed were backfilled with UnassignedStoreId.
        if (!HasAssignedStore())
        {
            return Result.Success();
        }

        if (StoreId != storeId)
        {
            return Result.Failure(AssistantErrors.ScopeMismatch);
        }

        return Result.Success();
    }

    public void AssignStoreIfMissing(Guid storeId)
    {
        if (!HasAssignedStore() && storeId != Guid.Empty)
        {
            StoreId = storeId;
        }
    }

    private bool HasAssignedStore() => StoreId != Guid.Empty && StoreId != UnassignedStoreId;

    public Result SetTitle(string? title, DateTime now)
    {
        string text = (title ?? string.Empty).Trim();
        if (text.Length > 200)
        {
            text = text[..200];
        }

        Title = text;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public void Touch(DateTime now) => UpdatedAtUtc = now;

    public void Close(DateTime now)
    {
        Status = ConversationStatus.Closed;
        ProcessingToken = null;
        ProcessingStartedAtUtc = null;
        UpdatedAtUtc = now;
    }

    public Result<Guid> TryAcquireLease(DateTime now, TimeSpan leaseTtl)
    {
        if (Status != ConversationStatus.Open)
        {
            return Result.Failure<Guid>(AssistantErrors.NotFound);
        }

        bool free = ProcessingToken is null;
        bool stale = ProcessingStartedAtUtc is DateTime started && now - started > leaseTtl;
        if (!free && !stale)
        {
            return Result.Failure<Guid>(AssistantErrors.ConversationBusy);
        }

        var token = Guid.NewGuid();
        ProcessingToken = token;
        ProcessingStartedAtUtc = now;
        UpdatedAtUtc = now;
        return token;
    }

    public Result RenewLease(Guid token, DateTime now)
    {
        if (ProcessingToken != token)
        {
            return Result.Failure(AssistantErrors.LeaseLost);
        }

        ProcessingStartedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result ReleaseLease(Guid token)
    {
        if (ProcessingToken != token)
        {
            return Result.Failure(AssistantErrors.LeaseLost);
        }

        ProcessingToken = null;
        ProcessingStartedAtUtc = null;
        return Result.Success();
    }

    public void ClearStaleLease(DateTime now)
    {
        ProcessingToken = null;
        ProcessingStartedAtUtc = null;
        UpdatedAtUtc = now;
    }

    public void SetSummary(string summary, Guid throughMessageId, DateTime now)
    {
        Summary = summary;
        SummaryThroughMessageId = throughMessageId;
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

public sealed class AgentTurn
{
    private static readonly Regex RequestIdPattern = new(
        "^[A-Za-z0-9_-]{16,64}$",
        RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(250));

    private AgentTurn()
    {
    }

    public Guid Id { get; private set; }
    public Guid ConversationId { get; private set; }
    public string RequestId { get; private set; } = string.Empty;
    public string RequestFingerprint { get; private set; } = string.Empty;
    public TurnStatus Status { get; private set; }
    public string BusinessAction { get; private set; } = nameof(BusinessActionStatus.None);
    public string UserText { get; private set; } = string.Empty;
    public string? AssistantText { get; private set; }
    public Guid? ProcessingToken { get; private set; }
    public string? ErrorCode { get; private set; }
    public string? ErrorMessage { get; private set; }
    public int? ErrorStatus { get; private set; }
    public int? RetryAfterSeconds { get; private set; }
    public string? ProviderTrace { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }

    public static Result<string> NormalizeRequestId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Convert.ToBase64String(RandomNumberGenerator.GetBytes(18))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');
        }

        string trimmed = value.Trim();
        return RequestIdPattern.IsMatch(trimmed)
            ? trimmed
            : Result.Failure<string>(AssistantErrors.Invalid);
    }

    public static string Fingerprint(string text)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(text ?? string.Empty));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static Result<AgentTurn> Start(
        Guid conversationId,
        string requestId,
        string userText,
        Guid processingToken,
        DateTime now)
    {
        string text = (userText ?? string.Empty).Trim();
        Result<string> normalized = NormalizeRequestId(requestId);
        if (normalized.IsFailure || conversationId == Guid.Empty || text.Length is 0 or > 8000)
        {
            return Result.Failure<AgentTurn>(AssistantErrors.Invalid);
        }

        return new AgentTurn
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            RequestId = normalized.Value,
            RequestFingerprint = Fingerprint(text),
            Status = TurnStatus.Running,
            BusinessAction = nameof(BusinessActionStatus.None),
            UserText = text,
            ProcessingToken = processingToken,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result EnsureFingerprint(string userText)
    {
        return string.Equals(RequestFingerprint, Fingerprint(userText), StringComparison.Ordinal)
            ? Result.Success()
            : Result.Failure(AssistantErrors.IdempotencyConflict);
    }

    public Result Complete(string assistantText, DateTime now, BusinessActionResult? action = null)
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
        ProcessingToken = null;
        RetryAfterSeconds = null;
        CompletedAtUtc = now;
        UpdatedAtUtc = now;
        if (action is { Status: BusinessActionStatus.Failed })
        {
            BusinessAction = nameof(BusinessActionStatus.Failed);
            ErrorCode = action.Value.ErrorCode;
            ErrorMessage = action.Value.ErrorMessage;
            ErrorStatus = null;
        }
        else if (action is { Status: BusinessActionStatus.Succeeded })
        {
            BusinessAction = nameof(BusinessActionStatus.Succeeded);
            ErrorCode = null;
            ErrorMessage = null;
            ErrorStatus = null;
        }
        else
        {
            BusinessAction = nameof(BusinessActionStatus.None);
            ErrorCode = null;
            ErrorMessage = null;
            ErrorStatus = null;
        }

        return Result.Success();
    }

    public void RecordProvider(string? json)
    {
        string text = (json ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return;
        }

        ProviderTrace = text.Length <= 2000 ? text : text[..2000];
    }

    public Result Fail(string code, string message, int status, DateTime now, int? retryAfterSeconds = null)
    {
        if (Status is TurnStatus.Completed or TurnStatus.Failed)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        string errorCode = (code ?? string.Empty).Trim();
        string errorMessage = (message ?? string.Empty).Trim();
        if (errorCode.Length is 0 || errorMessage.Length is 0)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        Status = TurnStatus.Failed;
        BusinessAction = nameof(BusinessActionStatus.None);
        AssistantText = null;
        ProcessingToken = null;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        ErrorStatus = status;
        RetryAfterSeconds = retryAfterSeconds;
        CompletedAtUtc = now;
        UpdatedAtUtc = now;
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
    public Guid CustomerId { get; private set; }
    public Guid StoreId { get; private set; }
    public MemoryCategory Category { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public string ValueHash { get; private set; } = string.Empty;
    public MemoryStatus Status { get; private set; }
    public Guid? SourceTurnId { get; private set; }
    public Guid? ProposedByUserId { get; private set; }
    public Guid? ConfirmedByUserId { get; private set; }
    public Guid? RejectedByUserId { get; private set; }
    public DateTime? ConfirmedAtUtc { get; private set; }
    public DateTime? RejectedAtUtc { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<CustomerMemory> Propose(
        Guid userId,
        Guid customerId,
        Guid storeId,
        MemoryCategory category,
        string content,
        DateTime now,
        Guid? sourceTurnId = null,
        DateTime? expiresAtUtc = null)
    {
        string text = (content ?? string.Empty).Trim();
        if (userId == Guid.Empty
            || customerId == Guid.Empty
            || storeId == Guid.Empty
            || text.Length is 0 or > 500)
        {
            return Result.Failure<CustomerMemory>(AssistantErrors.Invalid);
        }

        return new CustomerMemory
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CustomerId = customerId,
            StoreId = storeId,
            Category = category,
            Content = text,
            ValueHash = AgentTurn.Fingerprint(text.ToLowerInvariant()),
            Status = MemoryStatus.Proposed,
            SourceTurnId = sourceTurnId,
            ProposedByUserId = userId,
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Confirm(Guid actorUserId, DateTime now, string? expectedValueHash = null)
    {
        if (Status == MemoryStatus.Confirmed)
        {
            return Result.Success();
        }

        if (Status == MemoryStatus.Rejected || actorUserId == Guid.Empty)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        if (expectedValueHash is not null
            && !string.Equals(ValueHash, expectedValueHash.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(AssistantErrors.MemoryConfirmationConflict);
        }

        Status = MemoryStatus.Confirmed;
        ConfirmedByUserId = actorUserId;
        ConfirmedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Reject(Guid actorUserId, DateTime now)
    {
        if (Status == MemoryStatus.Rejected)
        {
            return Result.Success();
        }

        if (actorUserId == Guid.Empty)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        Status = MemoryStatus.Rejected;
        RejectedByUserId = actorUserId;
        RejectedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Update(string content, DateTime now)
    {
        if (Status == MemoryStatus.Rejected)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        string text = (content ?? string.Empty).Trim();
        if (text.Length is 0 or > 500)
        {
            return Result.Failure(AssistantErrors.Invalid);
        }

        Content = text;
        ValueHash = AgentTurn.Fingerprint(text.ToLowerInvariant());
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public bool IsActiveForContext(DateTime now) =>
        Status == MemoryStatus.Confirmed && (ExpiresAtUtc is null || ExpiresAtUtc > now);

    public bool MatchesScope(Guid customerId, Guid storeId) =>
        CustomerId == customerId && StoreId == storeId;
}

public sealed class CheckoutPreview
{
    private CheckoutPreview()
    {
    }

    public Guid Id { get; private set; }
    public Guid CartId { get; private set; }
    public Guid UserId { get; private set; }
    public string CartFingerprint { get; private set; } = string.Empty;
    public string Token { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; private set; }
    public DateTime? ConsumedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static CheckoutPreview Issue(
        Guid cartId,
        Guid userId,
        string cartFingerprint,
        string payloadJson,
        DateTime now,
        TimeSpan ttl)
    {
        return new CheckoutPreview
        {
            Id = Guid.NewGuid(),
            CartId = cartId,
            UserId = userId,
            CartFingerprint = cartFingerprint,
            Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(),
            PayloadJson = payloadJson,
            ExpiresAtUtc = now.Add(ttl),
            CreatedAtUtc = now
        };
    }

    public Result Consume(string token, string cartFingerprint, DateTime now)
    {
        if (ConsumedAtUtc is not null
            || now > ExpiresAtUtc
            || !string.Equals(Token, token, StringComparison.Ordinal)
            || !string.Equals(CartFingerprint, cartFingerprint, StringComparison.Ordinal))
        {
            return Result.Failure(AssistantErrors.PreviewInvalid);
        }

        ConsumedAtUtc = now;
        return Result.Success();
    }
}

public interface IAssistantRepository
{
    void AddConversation(Conversation conversation);
    Task<Conversation?> GetConversationAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Conversation>> ListConversationsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken);
    Task<Conversation?> GetOpenConversationAsync(
        Guid userId,
        Guid customerId,
        Guid storeId,
        CancellationToken cancellationToken);
    void AddMessage(ConversationMessage message);
    void AddTurn(AgentTurn turn);
    Task<AgentTurn?> GetTurnAsync(Guid id, CancellationToken cancellationToken);
    Task<AgentTurn?> GetTurnByRequestIdAsync(Guid conversationId, string requestId, CancellationToken cancellationToken);
    void AddMemory(CustomerMemory memory);
    Task<CustomerMemory?> GetMemoryAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerMemory>> ListActiveMemoriesAsync(
        Guid customerId,
        Guid storeId,
        DateTime now,
        int limit,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerMemory>> ListCustomerMemoriesAsync(
        Guid customerId,
        Guid storeId,
        DateTime now,
        CancellationToken cancellationToken);
    void RemoveMemory(CustomerMemory memory);
    Task<AgentTurn?> GetProcessingTurnAsync(Guid conversationId, CancellationToken cancellationToken);
    void AddCheckoutPreview(CheckoutPreview preview);
    Task<CheckoutPreview?> GetCheckoutPreviewByTokenAsync(string token, CancellationToken cancellationToken);
    Task<(IReadOnlyList<Conversation> Items, int Total)> SearchConversationsAsync(
        int page,
        int pageSize,
        Guid? userId,
        Guid? customerId,
        Guid? storeId,
        ConversationStatus? status,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<CustomerMemory> Items, int Total)> SearchMemoriesAsync(
        int page,
        int pageSize,
        Guid? customerId,
        Guid? storeId,
        MemoryStatus? status,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<AgentTurn> Items, int Total)> SearchTurnsAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        TurnStatus? status,
        CancellationToken cancellationToken);
    Task<(IReadOnlyList<ConversationMessage> Items, int Total)> SearchMessagesAsync(
        int page,
        int pageSize,
        Guid? conversationId,
        MessageRole? role,
        string? toolName,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<ConversationMessage>> ListMessagesForConversationAsync(
        Guid conversationId,
        int limit,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentTurn>> ListTurnsForConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<AgentTurn>> ListOrphanedTurnsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken);
    Task<IReadOnlyList<Conversation>> ListStaleLeasedConversationsAsync(DateTime olderThanUtc, int limit, CancellationToken cancellationToken);
    Task<int> PurgeClosedConversationsAsync(DateTime olderThanUtc, CancellationToken cancellationToken);
    Task<int> PurgeRejectedMemoriesAsync(DateTime olderThanUtc, CancellationToken cancellationToken);
    Task<int> PurgeToolMessagesAsync(DateTime olderThanUtc, CancellationToken cancellationToken);
}
