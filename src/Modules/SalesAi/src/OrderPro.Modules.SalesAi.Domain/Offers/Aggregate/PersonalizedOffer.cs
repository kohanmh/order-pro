using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.SalesAi.Domain.Offers;

public sealed class PersonalizedOffer : AggregateRoot<Guid>
{
    private PersonalizedOffer() { }

    private PersonalizedOffer(Guid id) : base(id)
    {
    }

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
        Guid? productId,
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
        DateTime? expiresAtUtc = null,
        OfferStatus status = OfferStatus.Proposed,
        OfferApprovalStatus approvalStatus = OfferApprovalStatus.AutoApproved)
    {
        if (customerId == Guid.Empty || amount < 0)
        {
            return Result.Failure<PersonalizedOffer>(SalesAiErrors.Invalid);
        }

        return new PersonalizedOffer(Guid.NewGuid())
        {
            CustomerId = customerId,
            StoreId = SalesAiText.EmptyToNull(storeId),
            UserId = SalesAiText.EmptyToNull(userId),
            PolicyId = SalesAiText.EmptyToNull(policyId),
            OpportunityId = SalesAiText.EmptyToNull(opportunityId),
            ProductId = SalesAiText.EmptyToNull(productId) ?? Guid.Empty,
            OfferKind = kind,
            TermsJson = string.IsNullOrWhiteSpace(termsJson) ? "{}" : SalesAiText.Trim(termsJson, 4000),
            Amount = amount,
            ListPrice = listPrice ?? 0m,
            DiscountPercent = discountPercent ?? 0m,
            SuggestedQuantity = suggestedQuantity <= 0 ? 1 : suggestedQuantity,
            Pitch = SalesAiText.Trim(pitch, 400),
            Reason = SalesAiText.Trim(reason, 4000),
            Status = status,
            ApprovalStatus = approvalStatus,
            ExpiresAtUtc = expiresAtUtc,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Update(
        Guid customerId,
        Guid? productId,
        decimal amount,
        DateTime now,
        Guid? storeId,
        Guid? userId,
        Guid? policyId,
        Guid? opportunityId,
        OfferKind kind,
        decimal? listPrice,
        decimal? discountPercent,
        int suggestedQuantity,
        string? pitch,
        string? reason,
        string? termsJson,
        DateTime? expiresAtUtc,
        OfferStatus status,
        OfferApprovalStatus approvalStatus)
    {
        if (customerId == Guid.Empty || amount < 0)
        {
            return Result.Failure(SalesAiErrors.Invalid);
        }

        CustomerId = customerId;
        StoreId = SalesAiText.EmptyToNull(storeId);
        UserId = SalesAiText.EmptyToNull(userId);
        PolicyId = SalesAiText.EmptyToNull(policyId);
        OpportunityId = SalesAiText.EmptyToNull(opportunityId);
        ProductId = SalesAiText.EmptyToNull(productId) ?? Guid.Empty;
        OfferKind = kind;
        TermsJson = string.IsNullOrWhiteSpace(termsJson) ? "{}" : SalesAiText.Trim(termsJson, 4000);
        Amount = amount;
        ListPrice = listPrice ?? 0m;
        DiscountPercent = discountPercent ?? 0m;
        SuggestedQuantity = suggestedQuantity <= 0 ? 1 : suggestedQuantity;
        Pitch = SalesAiText.Trim(pitch, 400);
        Reason = SalesAiText.Trim(reason, 4000);
        Status = status;
        ApprovalStatus = approvalStatus;
        ExpiresAtUtc = expiresAtUtc;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Accept()
    {
        if (ApprovalStatus is not (OfferApprovalStatus.AutoApproved or OfferApprovalStatus.Approved))
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        if (Status is OfferStatus.Accepted or OfferStatus.Applied)
        {
            return Result.Success();
        }

        // Admin seeds historically used Active; Presented is also apply-eligible.
        if (Status is not (OfferStatus.Proposed or OfferStatus.Active or OfferStatus.Presented))
        {
            return Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = OfferStatus.Accepted;
        UpdatedAtUtc = CreatedAtUtc;
        return Result.Success();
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
        if (Status == OfferStatus.Applied)
        {
            return Result.Success();
        }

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

    public Result Reject(DateTime now)
    {
        if (Status is OfferStatus.Applied or OfferStatus.Expired or OfferStatus.Rejected)
        {
            return Status == OfferStatus.Rejected
                ? Result.Success()
                : Result.Failure(SalesAiErrors.InvalidTransition);
        }

        Status = OfferStatus.Rejected;
        UpdatedAtUtc = now;
        return Result.Success();
    }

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
