using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain.Conversations;

public sealed class Conversation : AggregateRoot<Guid>
{
    public static readonly Guid UnassignedStoreId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    private Conversation()
    {
    }
    private Conversation(Guid id, Guid userId, Guid customerId, Guid storeId, DateTime now) : base(id)
    {
        UserId = userId;
        CustomerId = customerId;
        StoreId = storeId;
        Title = string.Empty;
        Status = ConversationStatus.Open;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }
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

        return new Conversation(Guid.NewGuid(), userId, customerId, storeId, now);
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
