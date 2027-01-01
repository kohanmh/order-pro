using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Assistant.Domain;

public sealed class CustomerMemory : AggregateRoot<Guid>
{
    private CustomerMemory()
    {
    }

    private CustomerMemory(Guid id) : base(id) { }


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

        return new CustomerMemory(Guid.NewGuid())
        {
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
