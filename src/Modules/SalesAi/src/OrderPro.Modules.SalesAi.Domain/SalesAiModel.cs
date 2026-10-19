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

public enum OpportunityType
{
    Replenish = 1,
    AbandonedCart = 2,
    Winback = 3,
    CrossSell = 4,
    UpsellPack = 5,
    CreditAvailable = 6,
    NewArrival = 7
}

public enum OpportunityStatus
{
    Open = 1,
    Accepted = 2,
    Dismissed = 3,
    Expired = 4
}

public enum OfferStatus
{
    Proposed = 1,
    Accepted = 2,
    Expired = 3,
    Draft = 4,
    Active = 5,
    Presented = 6,
    Applied = 7,
    Rejected = 8
}

public enum OfferKind
{
    Sku = 1,
    VolumeLadder = 2,
    Basket = 3,
    Credit = 4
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
    AppliedToCart = 6,
    Presented = 7,
    PolicyBlocked = 8,
    Created = 9,
    Rejected = 10
}

public enum VisitSlotStatus
{
    Open = 1,
    Completed = 2,
    Cancelled = 3,
    DraftReady = 4,
    Notified = 5,
    InProgress = 6,
    Skipped = 7,
    Failed = 8
}

public enum VisitChannel
{
    Both = 1,
    Sms = 2,
    Push = 3,
    None = 4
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
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public string RuleJson { get; private set; } = "{}";
    public bool IsActive { get; private set; }
    public int Priority { get; private set; }
    public decimal MaxDiscountPercent { get; private set; }
    public int MaxOffersPerDay { get; private set; }
    public decimal MinCartAmount { get; private set; }
    public bool RequireInStock { get; private set; }
    public bool AllowReplenish { get; private set; }
    public bool AllowAbandonedCart { get; private set; }
    public bool AllowWinback { get; private set; }
    public bool AllowCrossSell { get; private set; }
    public bool AllowUpsellPack { get; private set; }
    public bool AllowVolumeLadder { get; private set; }
    public bool AllowBasketDeal { get; private set; }
    public bool AllowCreditOffer { get; private set; }
    public int MaxCreditTermsDays { get; private set; }
    public int WinbackIdleDays { get; private set; }
    public decimal ReplenishCycleFactor { get; private set; }
    public string RfmLabelsIncludeJson { get; private set; } = "[]";
    public string RfmLabelsExcludeJson { get; private set; } = "[]";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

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
            Code = SalesAiText.Slug(normalized, 64),
            Name = normalized,
            Description = string.Empty,
            RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim(),
            IsActive = true,
            Priority = 100,
            MaxDiscountPercent = 15m,
            MaxOffersPerDay = 8,
            MinCartAmount = 0m,
            RequireInStock = true,
            AllowReplenish = true,
            AllowAbandonedCart = true,
            AllowWinback = true,
            AllowCrossSell = true,
            AllowUpsellPack = true,
            AllowVolumeLadder = true,
            AllowBasketDeal = true,
            AllowCreditOffer = true,
            MaxCreditTermsDays = 30,
            WinbackIdleDays = 45,
            ReplenishCycleFactor = 1.20m,
            RfmLabelsIncludeJson = "[]",
            RfmLabelsExcludeJson = "[]",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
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
    public Guid? StoreId { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? ProductId { get; private set; }
    public OpportunityType OpportunityType { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public decimal Score { get; private set; }
    public OpportunityStatus Status { get; private set; }
    public string MetadataJson { get; private set; } = "{}";
    public DateTime DetectedAtUtc { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public string Source { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<SalesOpportunity> Open(
        Guid customerId,
        Guid? productId,
        string title,
        decimal score,
        DateTime now,
        Guid? storeId = null,
        Guid? userId = null,
        OpportunityType type = OpportunityType.CrossSell,
        string? reason = null,
        string? metadataJson = null,
        DateTime? expiresAtUtc = null,
        string? source = null)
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
            StoreId = SalesAiText.EmptyToNull(storeId),
            UserId = SalesAiText.EmptyToNull(userId),
            ProductId = SalesAiText.EmptyToNull(productId),
            OpportunityType = type,
            Title = normalized,
            Reason = SalesAiText.Trim(reason, 4000),
            Score = score,
            Status = OpportunityStatus.Open,
            MetadataJson = string.IsNullOrWhiteSpace(metadataJson) ? "{}" : metadataJson.Trim(),
            DetectedAtUtc = now,
            ExpiresAtUtc = expiresAtUtc,
            Source = SalesAiText.Trim(source, 64),
            CreatedAtUtc = now
        };
    }

    public Result Update(
        Guid customerId,
        Guid? productId,
        string title,
        decimal score,
        Guid? storeId,
        Guid? userId,
        OpportunityType type,
        string? reason,
        string? metadataJson,
        DateTime? expiresAtUtc,
        string? source)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (customerId == Guid.Empty || normalized.Length is 0 or > 200)
        {
            return Result.Failure(SalesAiErrors.Invalid);
        }

        CustomerId = customerId;
        StoreId = SalesAiText.EmptyToNull(storeId);
        UserId = SalesAiText.EmptyToNull(userId);
        ProductId = SalesAiText.EmptyToNull(productId);
        OpportunityType = type;
        Title = normalized;
        Reason = SalesAiText.Trim(reason, 4000);
        Score = score;
        MetadataJson = string.IsNullOrWhiteSpace(metadataJson) ? "{}" : metadataJson.Trim();
        ExpiresAtUtc = expiresAtUtc;
        Source = SalesAiText.Trim(source, 64);
        return Result.Success();
    }

    public Result Accept() => Move(OpportunityStatus.Accepted);

    public Result Dismiss() => Move(OpportunityStatus.Dismissed);

    public Result Expire() => Move(OpportunityStatus.Expired);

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
    public Guid? StoreId { get; private set; }
    public Guid? UserId { get; private set; }
    public Guid? PolicyId { get; private set; }
    public Guid? OpportunityId { get; private set; }
    public Guid ProductId { get; private set; }
    public OfferKind OfferKind { get; private set; }
    public string TermsJson { get; private set; } = "{}";
    public decimal Amount { get; private set; }
    public decimal ListPrice { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public int SuggestedQuantity { get; private set; }
    public string Pitch { get; private set; } = string.Empty;
    public string Reason { get; private set; } = string.Empty;
    public OfferStatus Status { get; private set; }
    public OfferApprovalStatus ApprovalStatus { get; private set; }
    public DateTime? ExpiresAtUtc { get; private set; }
    public DateTime? PresentedAtUtc { get; private set; }
    public DateTime? AcceptedAtUtc { get; private set; }
    public DateTime? AppliedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<PersonalizedOffer> Propose(
        Guid customerId,
        Guid productId,
        decimal amount,
        DateTime now,
        Guid? storeId = null,
        Guid? userId = null,
        Guid? policyId = null,
        Guid? opportunityId = null,
        OfferKind kind = OfferKind.Sku,
        decimal? listPrice = null,
        decimal? discountPercent = null,
        int suggestedQuantity = 1,
        string? pitch = null,
        string? reason = null,
        string? termsJson = null,
        DateTime? expiresAtUtc = null)
    {
        if (customerId == Guid.Empty || productId == Guid.Empty || amount < 0)
        {
            return Result.Failure<PersonalizedOffer>(SalesAiErrors.Invalid);
        }

        return new PersonalizedOffer
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            StoreId = SalesAiText.EmptyToNull(storeId),
            UserId = SalesAiText.EmptyToNull(userId),
            PolicyId = SalesAiText.EmptyToNull(policyId),
            OpportunityId = SalesAiText.EmptyToNull(opportunityId),
            ProductId = productId,
            OfferKind = kind,
            TermsJson = string.IsNullOrWhiteSpace(termsJson) ? "{}" : termsJson.Trim(),
            Amount = amount,
            ListPrice = listPrice ?? 0m,
            DiscountPercent = discountPercent ?? 0m,
            SuggestedQuantity = suggestedQuantity <= 0 ? 1 : suggestedQuantity,
            Pitch = SalesAiText.Trim(pitch, 400),
            Reason = SalesAiText.Trim(reason, 4000),
            Status = OfferStatus.Proposed,
            ApprovalStatus = OfferApprovalStatus.AutoApproved,
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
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

    public Result Present(DateTime now)
    {
        Result moved = Move(OfferStatus.Presented);
        if (moved.IsSuccess)
        {
            PresentedAtUtc = now;
            UpdatedAtUtc = now;
        }

        return moved;
    }

    public Result Apply(DateTime now)
    {
        if (Status != OfferStatus.Accepted)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = OfferStatus.Applied;
        AppliedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Expire() => Move(OfferStatus.Expired);

    private Result Move(OfferStatus status)
    {
        if (Status != OfferStatus.Proposed)
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = status;
        UpdatedAtUtc = CreatedAtUtc;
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
    public Guid? ActorId { get; private set; }
    public OfferEventKind Kind { get; private set; }
    public string SnapshotJson { get; private set; } = "{}";
    public string RequestId { get; private set; } = string.Empty;
    public DateTime OccurredAtUtc { get; private set; }

    public static PersonalizedOfferEvent Record(
        Guid offerId,
        OfferEventKind kind,
        DateTime now,
        Guid? actorId = null,
        string? snapshotJson = null,
        string? requestId = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            OfferId = offerId,
            ActorId = SalesAiText.EmptyToNull(actorId),
            Kind = kind,
            SnapshotJson = string.IsNullOrWhiteSpace(snapshotJson) ? "{}" : snapshotJson.Trim(),
            RequestId = SalesAiText.Trim(requestId, 64),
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
    public Guid? CreatedBy { get; private set; }
    public DateOnly BriefingDate { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Notes { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public decimal RevenueTarget { get; private set; }
    public decimal? MaxDiscountPercent { get; private set; }
    public string PushBrandsJson { get; private set; } = "[]";
    public string PushProductIdsJson { get; private set; } = "[]";
    public string MandatoryProductIdsJson { get; private set; } = "[]";
    public string PromoOfWeek { get; private set; } = string.Empty;
    public string PriorityCustomerIdsJson { get; private set; } = "[]";
    public string PriorityStoreIdsJson { get; private set; } = "[]";
    public bool IsPublished { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<DailySalesBriefing> Write(Guid visitorUserId, DateOnly briefingDate, string body, DateTime now)
    {
        string text = (body ?? string.Empty).Trim();
        if (visitorUserId == Guid.Empty || text.Length is 0 or > 8000)
        {
            return Result.Failure<DailySalesBriefing>(SalesAiErrors.Invalid);
        }

        string title = text.Split('\n')[0].Trim();
        if (title.Length > 200)
        {
            title = title[..200];
        }

        return new DailySalesBriefing
        {
            Id = Guid.NewGuid(),
            VisitorUserId = visitorUserId,
            CreatedBy = visitorUserId,
            BriefingDate = briefingDate,
            Title = title,
            Notes = text,
            Body = text,
            PushBrandsJson = "[]",
            PushProductIdsJson = "[]",
            MandatoryProductIdsJson = "[]",
            PromoOfWeek = string.Empty,
            PriorityCustomerIdsJson = "[]",
            PriorityStoreIdsJson = "[]",
            IsPublished = false,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public void Replace(string body)
    {
        Body = (body ?? string.Empty).Trim();
        Notes = Body;
        string title = Body.Split('\n')[0].Trim();
        Title = title.Length > 200 ? title[..200] : title;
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
        Guid? opportunityId = null)
    {
        if (visitorUserId == Guid.Empty || endsAtUtc <= startsAtUtc)
        {
            return Result.Failure<VisitSlot>(SalesAiErrors.Invalid);
        }

        return new VisitSlot
        {
            Id = Guid.NewGuid(),
            VisitorUserId = visitorUserId,
            CustomerId = SalesAiText.EmptyToNull(customerId),
            StoreId = SalesAiText.EmptyToNull(storeId),
            BriefingId = SalesAiText.EmptyToNull(briefingId),
            OpportunityId = SalesAiText.EmptyToNull(opportunityId),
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

file static class SalesAiText
{
    public static Guid? EmptyToNull(Guid? value) => value is null || value == Guid.Empty ? null : value;

    public static string Trim(string? value, int max)
    {
        string text = (value ?? string.Empty).Trim();
        return text.Length <= max ? text : text[..max];
    }

    public static string Slug(string value, int max)
    {
        char[] chars = [.. value.Where(static ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_')];
        string slug = new string(chars).ToLowerInvariant();
        if (slug.Length == 0)
        {
            slug = "policy";
        }

        return slug.Length <= max ? slug : slug[..max];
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
    Task<IReadOnlyList<SalesOpportunity>> ListOpportunitiesAsync(CancellationToken cancellationToken);
    Task<SalesRoi> GetRoiAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SalesPolicy>> ListPoliciesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PersonalizedOffer>> ListOffersAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<PersonalizedOfferEvent>> ListOfferEventsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<DailySalesBriefing>> ListBriefingsAsync(CancellationToken cancellationToken);
    Task<int> CountOffersForCustomerOnUtcDateAsync(Guid customerId, DateTime utcDayStart, DateTime utcDayEnd, CancellationToken cancellationToken);
    void AddDecision(SalesDecision decision);
    Task<IReadOnlyList<SalesDecision>> ListDecisionsAsync(CancellationToken cancellationToken);
}
