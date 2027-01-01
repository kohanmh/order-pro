using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Visits;

public sealed class VisitSlot : AggregateRoot<Guid>
{
    private VisitSlot() { }

    private VisitSlot(Guid id) : base(id)
    {
    }

    public Guid VisitorUserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Guid? StoreId { get; private set; }
    public Guid? BriefingId { get; private set; }
    public Guid? OpportunityId { get; private set; }
    public Guid? JourneyRunId { get; private set; }
    public DateTime StartsAtUtc { get; private set; }
    public DateTime EndsAtUtc { get; private set; }
    public VisitSlotStatus Status { get; private set; }
    public VisitChannel Channel { get; private set; }
    public string DraftLinesJson { get; private set; } = "[]";
    public DateTime? DraftPreparedAtUtc { get; private set; }
    public DateTime? NotifiedAtUtc { get; private set; }
    public DateTime? OpenedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public string Outcome { get; private set; } = string.Empty;
    public string OutreachJson { get; private set; } = "{}";
    public string FollowupJson { get; private set; } = "{}";
    public string MetadataJson { get; private set; } = "{}";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<VisitSlot> Schedule(
        Guid visitorUserId,
        Guid? customerId,
        DateTime startsAtUtc,
        DateTime endsAtUtc,
        Guid? storeId = null,
        VisitChannel channel = VisitChannel.Both,
        Guid? briefingId = null,
        Guid? opportunityId = null,
        Guid? journeyRunId = null)
    {
        if (visitorUserId == Guid.Empty || endsAtUtc <= startsAtUtc)
        {
            return Result.Failure<VisitSlot>(SalesAiErrors.Invalid);
        }

        return new VisitSlot(Guid.NewGuid())
        {
            VisitorUserId = visitorUserId,
            CustomerId = SalesAiText.EmptyToNull(customerId),
            StoreId = SalesAiText.EmptyToNull(storeId),
            BriefingId = SalesAiText.EmptyToNull(briefingId),
            OpportunityId = SalesAiText.EmptyToNull(opportunityId),
            JourneyRunId = SalesAiText.EmptyToNull(journeyRunId),
            StartsAtUtc = startsAtUtc,
            EndsAtUtc = endsAtUtc,
            Status = VisitSlotStatus.Open,
            Channel = channel,
            DraftLinesJson = "[]",
            OutreachJson = "{}",
            FollowupJson = "{}",
            MetadataJson = "{}",
            CreatedAtUtc = startsAtUtc,
            UpdatedAtUtc = startsAtUtc
        };
    }

    public Result Update(
        Guid visitorUserId,
        Guid? customerId,
        DateTime startsAtUtc,
        DateTime endsAtUtc,
        DateTime now,
        Guid? storeId = null,
        Guid? briefingId = null,
        Guid? opportunityId = null,
        Guid? journeyRunId = null,
        VisitChannel? channel = null,
        string? metadataJson = null,
        string? followupJson = null,
        string? outcome = null)
    {
        if (Status is VisitSlotStatus.Completed or VisitSlotStatus.Cancelled)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        if (visitorUserId == Guid.Empty || endsAtUtc <= startsAtUtc)
        {
            return Result.Failure(SalesAiErrors.Invalid);
        }

        VisitorUserId = visitorUserId;
        CustomerId = SalesAiText.EmptyToNull(customerId);
        StoreId = SalesAiText.EmptyToNull(storeId);
        BriefingId = SalesAiText.EmptyToNull(briefingId);
        OpportunityId = SalesAiText.EmptyToNull(opportunityId);
        JourneyRunId = SalesAiText.EmptyToNull(journeyRunId);
        StartsAtUtc = startsAtUtc;
        EndsAtUtc = endsAtUtc;
        if (channel is VisitChannel nextChannel)
        {
            Channel = nextChannel;
        }

        if (metadataJson is not null)
        {
            MetadataJson = string.IsNullOrWhiteSpace(metadataJson) ? "{}" : SalesAiText.Trim(metadataJson, 4000);
        }

        if (followupJson is not null)
        {
            FollowupJson = string.IsNullOrWhiteSpace(followupJson) ? "{}" : SalesAiText.Trim(followupJson, 4000);
        }

        if (outcome is not null)
        {
            Outcome = SalesAiText.Trim(outcome, 16);
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Complete() => Move(VisitSlotStatus.Completed);

    public Result Cancel() => Move(VisitSlotStatus.Cancelled);

    public Result MarkDraftReady(string draftLinesJson, DateTime now)
    {
        if (Status is VisitSlotStatus.Completed or VisitSlotStatus.Cancelled)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        DraftLinesJson = string.IsNullOrWhiteSpace(draftLinesJson) ? "[]" : draftLinesJson.Trim();
        Status = VisitSlotStatus.DraftReady;
        DraftPreparedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result MarkNotified(string outreachJson, DateTime now)
    {
        if (Status is VisitSlotStatus.Completed or VisitSlotStatus.Cancelled)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        OutreachJson = string.IsNullOrWhiteSpace(outreachJson) ? "{}" : outreachJson.Trim();
        Status = VisitSlotStatus.Notified;
        NotifiedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    private Result Move(VisitSlotStatus status)
    {
        if (Status is VisitSlotStatus.Completed or VisitSlotStatus.Cancelled)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = status;
        if (status == VisitSlotStatus.Completed)
        {
            CompletedAtUtc = StartsAtUtc;
        }

        UpdatedAtUtc = StartsAtUtc;
        return Result.Success();
    }
}
