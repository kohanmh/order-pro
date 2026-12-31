using OrderPro.Modules.Engagement.Domain.PushCampaigns.PushCampaignRecipients;
using System.Text;

namespace OrderPro.Modules.Engagement.Domain.PushCampaigns;

public sealed class PushCampaign : Entity<Guid>
{
    private readonly List<PushCampaignRecipient> _recipients = [];

    private PushCampaign()
    {
    }
    private PushCampaign(
        Guid id,
        Guid createdBy,
        string title,
        string body,
        CampaignAudienceKind audienceKind,
        string targetPath,
        string? mediaObjectKey,
        DateTime now) : base(id)
    {
        CreatedBy = createdBy;
        Title = title.Trim();
        Body = body.Trim();
        AudienceKind = audienceKind;
        TargetPath = targetPath.Trim();
        MediaObjectKey = mediaObjectKey?.Trim();
        MediaKind = PushMediaKind.None;
        LastError = string.Empty;
        Status = CampaignStatus.Draft;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public Guid CreatedBy { get; private set; }
    public string Title { get; private set; } = null!;
    public string Body { get; private set; } = null!;
    public CampaignAudienceKind AudienceKind { get; private set; }
    public string AudienceSpecification { get; private set; } = "{}";
    public string TargetPath { get; private set; } = null!;
    public string? MediaObjectKey { get; private set; }
    public PushMediaKind MediaKind { get; private set; } = PushMediaKind.None;
    public string? PosterObjectKey { get; private set; }
    public string LastError { get; private set; } = string.Empty;
    public CampaignStatus Status { get; private set; }
    public int RecipientCount { get; private set; }
    public int SubscriptionCount { get; private set; }
    public int SentCount { get; private set; }
    public int FailedCount { get; private set; }
    public DateTime? QueuedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<PushCampaignRecipient> Recipients => _recipients.AsReadOnly();

    public static Result<PushCampaign> Create(
        Guid createdBy,
        string title,
        string body,
        CampaignAudienceKind audienceKind,
        string targetPath,
        string? mediaObjectKey,
        DateTime now)
    {
        if (createdBy == Guid.Empty)
        {
            return Result.Failure<PushCampaign>(CampaignErrors.IdentifiersRequired);
        }

        Result content = ValidateContent(title, body, targetPath, mediaObjectKey);
        if (content.IsFailure)
        {
            return Result.Failure<PushCampaign>(content.Error);
        }

        return new PushCampaign(
            Guid.NewGuid(),
            createdBy,
            title,
            body,
            audienceKind,
            targetPath,
            mediaObjectKey,
            now);
    }

    public Result SetAudienceSpecification(string canonicalJson, DateTime now)
    {
        if (Status != CampaignStatus.Draft)
        {
            return Result.Failure(CampaignErrors.AudienceLocked);
        }

        if (string.IsNullOrWhiteSpace(canonicalJson) || canonicalJson.Length > 4000)
        {
            return Result.Failure(CampaignErrors.InvalidAudienceSpecification);
        }

        AudienceSpecification = canonicalJson;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Edit(
        string title,
        string body,
        CampaignAudienceKind audienceKind,
        string targetPath,
        string? mediaObjectKey,
        DateTime now)
    {
        if (Status != CampaignStatus.Draft)
        {
            return Result.Failure(CampaignErrors.OnlyDraftCanEdit);
        }

        Result content = ValidateContent(title, body, targetPath, mediaObjectKey);
        if (content.IsFailure)
        {
            return content;
        }

        Title = title.Trim();
        Body = body.Trim();
        AudienceKind = audienceKind;
        TargetPath = targetPath.Trim();
        MediaObjectKey = mediaObjectKey?.Trim();
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result EnsureCanDelete()
    {
        return Status == CampaignStatus.Draft
            ? Result.Success()
            : Result.Failure(CampaignErrors.OnlyDraftCanDelete);
    }

    public Result Queue(DateTime now)
    {
        if (Status != CampaignStatus.Draft)
        {
            return Result.Failure(CampaignErrors.OnlyDraftCanQueue);
        }

        Status = CampaignStatus.Queued;
        QueuedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    /// <summary>
    /// Freeze delivery targets before leaving Draft. Call while still Draft, then Queue/Start.
    /// </summary>
    public Result SnapshotRecipients(IReadOnlyList<(Guid UserId, string SubscriptionReference)> targets, DateTime now)
    {
        if (Status != CampaignStatus.Draft)
        {
            return Result.Failure(CampaignErrors.OnlyDraftCanQueue);
        }

        if (_recipients.Count > 0)
        {
            return Result.Failure(CampaignErrors.OperationConflict);
        }

        foreach ((Guid userId, string subscriptionReference) in targets)
        {
            Result<PushCampaignRecipient> created =
                PushCampaignRecipient.Create(Id, userId, subscriptionReference, now);
            if (created.IsFailure)
            {
                return Result.Failure(created.Error);
            }

            _recipients.Add(created.Value);
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Start(int recipientCount, int subscriptionCount, DateTime now)
    {
        if (Status is not (CampaignStatus.Queued or CampaignStatus.Sending))
        {
            return Result.Failure(CampaignErrors.NotQueued);
        }

        if (recipientCount < 0 || subscriptionCount < 0 || subscriptionCount < recipientCount)
        {
            return Result.Failure(CampaignErrors.InvalidSubscriptionCount);
        }

        RecipientCount = recipientCount;
        SubscriptionCount = subscriptionCount;
        UpdatedAtUtc = now;
        if (subscriptionCount == 0)
        {
            Status = CampaignStatus.NoRecipients;
            CompletedAtUtc = now;
            return Result.Success();
        }

        Status = CampaignStatus.Sending;
        return Result.Success();
    }

    public Result Complete(int sentCount, int failedCount, DateTime now)
    {
        if (Status != CampaignStatus.Sending)
        {
            return Result.Failure(CampaignErrors.NotSending);
        }

        if (sentCount < 0 || failedCount < 0 || sentCount + failedCount != SubscriptionCount)
        {
            return Result.Failure(CampaignErrors.InvalidCompletionCounts);
        }

        SentCount = sentCount;
        FailedCount = failedCount;
        CompletedAtUtc = now;
        UpdatedAtUtc = now;
        Status = ResolveCompletionStatus(sentCount, SubscriptionCount);
        if (Status == CampaignStatus.Failed)
        {
            LastError = "push_delivery_failed";
        }

        return Result.Success();
    }

    public Result SetMedia(PushMediaKind kind, string? objectKey, string? posterObjectKey, DateTime now)
    {
        if (Status != CampaignStatus.Draft)
        {
            return Result.Failure(CampaignErrors.OnlyDraftCanEdit);
        }

        MediaKind = kind;
        MediaObjectKey = objectKey?.Trim();
        PosterObjectKey = posterObjectKey?.Trim();
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result RecordError(string error, DateTime now)
    {
        LastError = (error ?? string.Empty).Trim();
        if (LastError.Length > 2000)
        {
            LastError = LastError[..2000];
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }

    private static CampaignStatus ResolveCompletionStatus(int sentCount, int subscriptionCount)
    {
        if (sentCount == subscriptionCount)
        {
            return CampaignStatus.Sent;
        }

        return sentCount == 0 ? CampaignStatus.Failed : CampaignStatus.Partial;
    }

    private static Result ValidateContent(string title, string body, string targetPath, string? mediaObjectKey)
    {
        if (string.IsNullOrWhiteSpace(title) || TextLength(title.Trim()) > 120)
        {
            return Result.Failure(CampaignErrors.InvalidTitle);
        }

        if (string.IsNullOrWhiteSpace(body) || TextLength(body.Trim()) > 1000)
        {
            return Result.Failure(CampaignErrors.InvalidBody);
        }

        Result path = ValidateInternalPath(targetPath);
        if (path.IsFailure)
        {
            return path;
        }

        if (mediaObjectKey?.Length > 500)
        {
            return Result.Failure(CampaignErrors.MediaReferenceTooLong);
        }

        int bytes = Encoding.UTF8.GetByteCount(title)
            + Encoding.UTF8.GetByteCount(body)
            + Encoding.UTF8.GetByteCount(targetPath ?? string.Empty)
            + Encoding.UTF8.GetByteCount(mediaObjectKey ?? string.Empty);
        if (bytes > 3_072)
        {
            return Result.Failure(CampaignErrors.PayloadTooLarge);
        }

        return Result.Success();
    }

    private static Result ValidateInternalPath(string targetPath)
    {
        if (string.IsNullOrEmpty(targetPath))
        {
            return Result.Success();
        }

        if (!targetPath.StartsWith('/')
            || targetPath.StartsWith("//", StringComparison.Ordinal)
            || targetPath.Contains('\\')
            || targetPath.Any(char.IsControl)
            || Uri.TryCreate(targetPath, UriKind.Absolute, out _))
        {
            return Result.Failure(CampaignErrors.InvalidTargetPath);
        }

        return Result.Success();
    }

    private static int TextLength(string value) => value.EnumerateRunes().Count();
}
