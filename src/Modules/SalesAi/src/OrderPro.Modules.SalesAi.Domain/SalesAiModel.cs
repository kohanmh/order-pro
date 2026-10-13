using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain;

public static class SalesAiErrors
{
    public static readonly Error Invalid = Error.Problem("SalesAi.Invalid", "The sales intelligence request is invalid");
    public static readonly Error NotFound = Error.NotFound("SalesAi.NotFound", "The sales intelligence record was not found");
    public static readonly Error InvalidTransition = Error.Problem("SalesAi.InvalidTransition", "The record cannot move to that status");
    public static readonly Error DailyCapExceeded = Error.Problem("SalesAi.DailyCapExceeded", "The daily offer cap for this policy has been reached");
    public static readonly Error ProductNotOrderable = Error.Problem("SalesAi.ProductNotOrderable", "The product is not orderable");
    public static readonly Error OutreachBlocked = Error.Problem("SalesAi.OutreachBlocked", "Visit outreach is blocked by consent or channel kill-switch");
    public static readonly Error CartApplyFailed = Error.Problem("SalesAi.CartApplyFailed", "The offer could not be applied to the cart");

    public static Error PolicyBlocked(string reason) =>
        Error.Problem("SalesAi.PolicyBlocked", string.IsNullOrWhiteSpace(reason) ? "The suggestion violates an active sales policy" : reason.Trim());
}

public enum OpportunityStatus
{
    Open = 1,
    Accepted = 2,
    Dismissed = 3
}

public enum OfferStatus
{
    Proposed = 1,
    Accepted = 2,
    Expired = 3
}

public enum OfferApprovalStatus
{
    AutoApproved = 1,
    PendingManager = 2,
    Approved = 3,
    Rejected = 4
}

public enum OfferEventKind
{
    Proposed = 1,
    Accepted = 2,
    Expired = 3,
    ManagerApproved = 4,
    ManagerRejected = 5,
    AppliedToCart = 6
}

public enum VisitSlotStatus
{
    Open = 1,
    Completed = 2,
    Cancelled = 3,
    DraftReady = 4,
    Notified = 5
}

public enum SalesDecisionKind
{
    Opportunity = 1,
    Offer = 2,
    VisitOutreach = 3
}

public enum SalesDecisionOutcome
{
    Allowed = 1,
    Blocked = 2
}

public sealed record SalesPolicyRules(string Code, int Priority, decimal? MaxDiscountPercent, int? MaxOffersPerDay);

public sealed class SalesPolicy
{
    private SalesPolicy()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string RuleJson { get; private set; } = "{}";
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<SalesPolicy> Create(string name, string? ruleJson, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<SalesPolicy>(SalesAiErrors.Invalid);
        }

        return new SalesPolicy
        {
            Id = Guid.NewGuid(),
            Name = normalized,
            RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim(),
            IsActive = true,
            CreatedAtUtc = now
        };
    }
}

public sealed class SalesOpportunity
{
    private SalesOpportunity()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid? ProductId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public decimal Score { get; private set; }
    public OpportunityStatus Status { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<SalesOpportunity> Open(Guid customerId, Guid? productId, string title, decimal score, DateTime now)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (customerId == Guid.Empty || normalized.Length is 0 or > 200)
        {
            return Result.Failure<SalesOpportunity>(SalesAiErrors.Invalid);
        }

        return new SalesOpportunity
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            ProductId = productId is null || productId == Guid.Empty ? null : productId,
            Title = normalized,
            Score = score,
            Status = OpportunityStatus.Open,
            CreatedAtUtc = now
        };
    }

    public Result Accept() => Move(OpportunityStatus.Accepted);

    public Result Dismiss() => Move(OpportunityStatus.Dismissed);

    private Result Move(OpportunityStatus status)
    {
        if (Status != OpportunityStatus.Open)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = status;
        return Result.Success();
    }
}

public sealed class PersonalizedOffer
{
    private PersonalizedOffer()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid ProductId { get; private set; }
    public decimal Amount { get; private set; }
    public OfferStatus Status { get; private set; }
    public OfferApprovalStatus ApprovalStatus { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<PersonalizedOffer> Propose(Guid customerId, Guid productId, decimal amount, DateTime now)
    {
        if (customerId == Guid.Empty || productId == Guid.Empty || amount < 0)
        {
            return Result.Failure<PersonalizedOffer>(SalesAiErrors.Invalid);
        }

        return new PersonalizedOffer
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            ProductId = productId,
            Amount = amount,
            Status = OfferStatus.Proposed,
            ApprovalStatus = OfferApprovalStatus.AutoApproved,
            CreatedAtUtc = now
        };
    }

    public Result Accept()
    {
        if (ApprovalStatus is not (OfferApprovalStatus.AutoApproved or OfferApprovalStatus.Approved))
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        return Move(OfferStatus.Accepted);
    }

    public Result Expire() => Move(OfferStatus.Expired);

    private Result Move(OfferStatus status)
    {
        if (Status != OfferStatus.Proposed)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = status;
        return Result.Success();
    }

    public Result RequestManagerApproval()
    {
        if (Status != OfferStatus.Proposed || ApprovalStatus != OfferApprovalStatus.AutoApproved)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        ApprovalStatus = OfferApprovalStatus.PendingManager;
        return Result.Success();
    }

    public Result ManagerApprove()
    {
        if (ApprovalStatus != OfferApprovalStatus.PendingManager)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        ApprovalStatus = OfferApprovalStatus.Approved;
        return Result.Success();
    }

    public Result ManagerReject()
    {
        if (ApprovalStatus != OfferApprovalStatus.PendingManager)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        ApprovalStatus = OfferApprovalStatus.Rejected;
        return Result.Success();
    }
}

public sealed class PersonalizedOfferEvent
{
    private PersonalizedOfferEvent()
    {
    }

    public Guid Id { get; private set; }
    public Guid OfferId { get; private set; }
    public OfferEventKind Kind { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public static PersonalizedOfferEvent Record(Guid offerId, OfferEventKind kind, DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            OfferId = offerId,
            Kind = kind,
            OccurredAtUtc = now
        };
}

public sealed class DailySalesBriefing
{
    private DailySalesBriefing()
    {
    }

    public Guid Id { get; private set; }
    public Guid VisitorUserId { get; private set; }
    public DateOnly BriefingDate { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public bool IsPublished { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<DailySalesBriefing> Write(Guid visitorUserId, DateOnly briefingDate, string body, DateTime now)
    {
        string text = (body ?? string.Empty).Trim();
        if (visitorUserId == Guid.Empty || text.Length is 0 or > 8000)
        {
            return Result.Failure<DailySalesBriefing>(SalesAiErrors.Invalid);
        }

        return new DailySalesBriefing
        {
            Id = Guid.NewGuid(),
            VisitorUserId = visitorUserId,
            BriefingDate = briefingDate,
            Body = text,
            IsPublished = false,
            CreatedAtUtc = now
        };
    }

    public void Replace(string body)
    {
        Body = (body ?? string.Empty).Trim();
    }

    public void Publish() => IsPublished = true;

    public void Unpublish() => IsPublished = false;
}

public sealed class VisitSlot
{
    private VisitSlot()
    {
    }

    public Guid Id { get; private set; }
    public Guid VisitorUserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public DateTime StartsAtUtc { get; private set; }
    public DateTime EndsAtUtc { get; private set; }
    public VisitSlotStatus Status { get; private set; }
    public string DraftLinesJson { get; private set; } = "[]";
    public string OutreachJson { get; private set; } = "{}";

    public static Result<VisitSlot> Schedule(Guid visitorUserId, Guid? customerId, DateTime startsAtUtc, DateTime endsAtUtc)
    {
        if (visitorUserId == Guid.Empty || endsAtUtc <= startsAtUtc)
        {
            return Result.Failure<VisitSlot>(SalesAiErrors.Invalid);
        }

        return new VisitSlot
        {
            Id = Guid.NewGuid(),
            VisitorUserId = visitorUserId,
            CustomerId = customerId is null || customerId == Guid.Empty ? null : customerId,
            StartsAtUtc = startsAtUtc,
            EndsAtUtc = endsAtUtc,
            Status = VisitSlotStatus.Open,
            DraftLinesJson = "[]",
            OutreachJson = "{}"
        };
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
        _ = now;
        return Result.Success();
    }

    public Result MarkNotified(string outreachJson)
    {
        if (Status is VisitSlotStatus.Completed or VisitSlotStatus.Cancelled)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        OutreachJson = string.IsNullOrWhiteSpace(outreachJson) ? "{}" : outreachJson.Trim();
        Status = VisitSlotStatus.Notified;
        return Result.Success();
    }

    private Result Move(VisitSlotStatus status)
    {
        if (Status is VisitSlotStatus.Completed or VisitSlotStatus.Cancelled)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = status;
        return Result.Success();
    }
}

public sealed class SalesDecision
{
    private SalesDecision()
    {
    }

    public Guid Id { get; private set; }
    public SalesDecisionKind Kind { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Guid? ProductId { get; private set; }
    public SalesDecisionOutcome Outcome { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }

    public static SalesDecision Record(
        SalesDecisionKind kind,
        Guid? customerId,
        Guid? productId,
        SalesDecisionOutcome outcome,
        string reason,
        DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            CustomerId = customerId is null || customerId == Guid.Empty ? null : customerId,
            ProductId = productId is null || productId == Guid.Empty ? null : productId,
            Outcome = outcome,
            Reason = string.IsNullOrWhiteSpace(reason) ? string.Empty : reason.Trim(),
            OccurredAtUtc = now
        };
}

public sealed record SalesRoi(int AcceptedOffers, decimal AcceptedAmount);

public interface ISalesAiRepository
{
    void AddPolicy(SalesPolicy policy);
    void AddOpportunity(SalesOpportunity opportunity);
    Task<SalesOpportunity?> GetOpportunityAsync(Guid id, CancellationToken cancellationToken);
    void AddOffer(PersonalizedOffer offer);
    Task<PersonalizedOffer?> GetOfferAsync(Guid id, CancellationToken cancellationToken);
    void AddOfferEvent(PersonalizedOfferEvent offerEvent);
    Task<DailySalesBriefing?> GetBriefingAsync(Guid visitorUserId, DateOnly briefingDate, CancellationToken cancellationToken);
    void AddBriefing(DailySalesBriefing briefing);
    void AddVisit(VisitSlot visit);
    Task<VisitSlot?> GetVisitAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<VisitSlot>> ListVisitsAsync(CancellationToken cancellationToken);
    Task<DailySalesBriefing?> GetBriefingByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<SalesOpportunity>> ListOpenOpportunitiesAsync(Guid customerId, CancellationToken cancellationToken);
    Task<SalesRoi> GetRoiAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SalesPolicy>> ListPoliciesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PersonalizedOffer>> ListOffersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PersonalizedOfferEvent>> ListOfferEventsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<DailySalesBriefing>> ListBriefingsAsync(CancellationToken cancellationToken);
    Task<int> CountOffersForCustomerOnUtcDateAsync(Guid customerId, DateTime utcDayStart, DateTime utcDayEnd, CancellationToken cancellationToken);
    void AddDecision(SalesDecision decision);
    Task<IReadOnlyList<SalesDecision>> ListDecisionsAsync(CancellationToken cancellationToken);
}
