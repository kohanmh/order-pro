
using OrderPro.Modules.Engagement.Domain.PushCampaigns;
namespace OrderPro.Modules.Engagement.Domain.PushCampaigns.PushCampaignRecipients;

public sealed class PushCampaignRecipient : Entity<Guid>
{
    private PushCampaignRecipient()
    {
    }
    private PushCampaignRecipient(
            Guid id,
            Guid campaignId,
            Guid userId,
            string subscriptionReference,
            DateTime now) : base(id)
    {
        CampaignId = campaignId;
        UserId = userId;
        SubscriptionReference = subscriptionReference.Trim();
        Status = CampaignRecipientStatus.Pending;
        NextAttemptAtUtc = now;
        CreatedAtUtc = now;
    }
    public Guid CampaignId { get; private set; }
    public Guid UserId { get; private set; }
    public string SubscriptionReference { get; private set; } = null!;
    public CampaignRecipientStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public DateTime? AttemptedAtUtc { get; private set; }
    public DateTime? NextAttemptAtUtc { get; private set; }
    public string? LeaseOwner { get; private set; }
    public DateTime? LeaseExpiresAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public PushCampaign Campaign { get; private set; } = null!;

    public static Result<PushCampaignRecipient> Create(
        Guid campaignId,
        Guid userId,
        string subscriptionReference,
        DateTime now)
    {
        if (campaignId == Guid.Empty || userId == Guid.Empty || string.IsNullOrWhiteSpace(subscriptionReference))
        {
            return Result.Failure<PushCampaignRecipient>(CampaignErrors.RecipientIdentityRequired);
        }

        return new PushCampaignRecipient(
            Guid.NewGuid(),
            campaignId,
            userId,
            subscriptionReference,
            now);
    }

    public Result Claim(string owner, DateTime now, TimeSpan lease)
    {
        if (string.IsNullOrWhiteSpace(owner) || lease <= TimeSpan.Zero)
        {
            return Result.Failure(CampaignErrors.LeaseRequired);
        }

        if (Status is CampaignRecipientStatus.Sent or CampaignRecipientStatus.Failed
            || LeaseExpiresAtUtc > now && LeaseOwner != owner)
        {
            return Result.Failure(CampaignErrors.NotClaimable);
        }

        Status = CampaignRecipientStatus.Sending;
        LeaseOwner = owner;
        LeaseExpiresAtUtc = now.Add(lease);
        AttemptCount++;
        AttemptedAtUtc = now;
        return Result.Success();
    }

    public Result MarkSent(string owner)
    {
        Result lease = EnsureLease(owner);
        if (lease.IsFailure)
        {
            return lease;
        }

        Status = CampaignRecipientStatus.Sent;
        ClearLease();
        NextAttemptAtUtc = null;
        return Result.Success();
    }

    public Result Retry(string owner, DateTime nextAttempt)
    {
        Result lease = EnsureLease(owner);
        if (lease.IsFailure)
        {
            return lease;
        }

        Status = CampaignRecipientStatus.Pending;
        ClearLease();
        NextAttemptAtUtc = nextAttempt;
        return Result.Success();
    }

    public Result MarkFailed(string owner)
    {
        Result lease = EnsureLease(owner);
        if (lease.IsFailure)
        {
            return lease;
        }

        Status = CampaignRecipientStatus.Failed;
        ClearLease();
        NextAttemptAtUtc = null;
        return Result.Success();
    }

    public void ApplyProviderOutcome(bool succeeded, bool final, DateTime now)
    {
        AttemptedAtUtc = now;
        AttemptCount++;
        if (succeeded)
        {
            Status = CampaignRecipientStatus.Sent;
            NextAttemptAtUtc = null;
            return;
        }

        Status = final ? CampaignRecipientStatus.Failed : CampaignRecipientStatus.Pending;
        NextAttemptAtUtc = final ? null : now;
    }

    private Result EnsureLease(string owner)
    {
        return string.Equals(LeaseOwner, owner, StringComparison.Ordinal)
            ? Result.Success()
            : Result.Failure(CampaignErrors.LeaseNotOwned);
    }

    private void ClearLease()
    {
        LeaseOwner = null;
        LeaseExpiresAtUtc = null;
    }
}
