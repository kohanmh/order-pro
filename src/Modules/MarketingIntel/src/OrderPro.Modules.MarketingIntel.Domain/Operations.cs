using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain;

public enum DeliveryStatus
{
    Queued = 1,
    Sent = 2,
    Failed = 3,
    Delivered = 4
}

public enum ExecutionStatus
{
    Pending = 1,
    Skipped = 2,
    Sent = 3,
    Failed = 4,
    Converted = 5
}

public enum JourneyRunStatus
{
    Active = 1,
    Completed = 2,
    Cancelled = 3,
    Waiting = 4,
    Exited = 5
}

public sealed class ContentDraft
{
    private ContentDraft()
    {
    }

    public Guid Id { get; private set; }
    public Guid CampaignId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public string PolicyFlagsJson { get; private set; } = "[]";
    public bool Approved { get; private set; }
    public Guid? CreatedBy { get; private set; }
    public Guid? ApprovedBy { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ContentDraft> Create(Guid campaignId, string title, string? body, DateTime now, Guid? createdBy = null, string? policyFlagsJson = null)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (campaignId == Guid.Empty || normalized.Length is 0 or > 200)
        {
            return Result.Failure<ContentDraft>(MarketingIntelErrors.Invalid);
        }

        return new ContentDraft
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            Title = normalized,
            Body = body ?? string.Empty,
            PolicyFlagsJson = string.IsNullOrWhiteSpace(policyFlagsJson) ? "[]" : policyFlagsJson.Trim(),
            CreatedBy = CustomerEvent.EmptyToNull(createdBy),
            CreatedAtUtc = now
        };
    }

    public Result Approve(Guid approverId, DateTime now)
    {
        if (Approved)
        {
            return Result.Success();
        }

        if (approverId == Guid.Empty)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Approved = true;
        ApprovedBy = approverId;
        ApprovedAtUtc = now;
        return Result.Success();
    }
}

public sealed class OutboundWebhook
{
    private OutboundWebhook()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Url { get; private set; } = string.Empty;
    public string Secret { get; private set; } = string.Empty;
    public bool IsActive { get; private set; }
    public string EventsJson { get; private set; } = "[]";
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<OutboundWebhook> Create(string name, string destination, string secret, string? eventsJson, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 120 || !WebhookUrl.IsPublicHttps(destination) || string.IsNullOrWhiteSpace(secret))
        {
            return Result.Failure<OutboundWebhook>(MarketingIntelErrors.Invalid);
        }

        return new OutboundWebhook
        {
            Id = Guid.NewGuid(),
            Name = normalized,
            Url = destination.Trim(),
            Secret = secret.Trim(),
            IsActive = true,
            EventsJson = string.IsNullOrWhiteSpace(eventsJson) ? "[]" : eventsJson.Trim(),
            CreatedAtUtc = now
        };
    }

    public void Toggle() => IsActive = !IsActive;
}

public static class WebhookUrl
{
    public static bool IsPublicHttps(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return false;
        }

        if (uri.Port is not (443 or -1))
        {
            return false;
        }

        string host = uri.Host;
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host is "127.0.0.1" or "::1")
        {
            return false;
        }

        if (System.Net.IPAddress.TryParse(host, out System.Net.IPAddress? address)
            && (System.Net.IPAddress.IsLoopback(address) || IsPrivate(address)))
        {
            return false;
        }

        return true;
    }

    private static bool IsPrivate(System.Net.IPAddress address)
    {
        byte[] bytes = address.GetAddressBytes();
        if (bytes.Length != 4)
        {
            return false;
        }

        return bytes[0] == 10
            || bytes[0] == 192 && bytes[1] == 168
            || bytes[0] == 172 && bytes[1] is >= 16 and <= 31;
    }
}

public sealed class ChannelDeliveryLog
{
    private ChannelDeliveryLog()
    {
    }

    public Guid Id { get; private set; }
    public Guid? UserId { get; private set; }
    public IntelChannel Channel { get; private set; }
    public DeliveryStatus Status { get; private set; }
    public string Provider { get; private set; } = string.Empty;
    public string ExternalId { get; private set; } = string.Empty;
    public Guid? CampaignId { get; private set; }
    public Guid? ExecutionId { get; private set; }
    public string ErrorCode { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static ChannelDeliveryLog Queue(
        Guid? userId,
        IntelChannel channel,
        Guid? campaignId,
        Guid? executionId,
        DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = CustomerEvent.EmptyToNull(userId),
            Channel = channel,
            Status = DeliveryStatus.Queued,
            CampaignId = CustomerEvent.EmptyToNull(campaignId),
            ExecutionId = CustomerEvent.EmptyToNull(executionId),
            PayloadJson = "{}",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

    public void ApplyCallback(DeliveryStatus status, string? provider, string? externalId, string? errorCode, DateTime now)
    {
        Status = status;
        if (!string.IsNullOrWhiteSpace(provider))
        {
            Provider = CustomerEvent.Trim(provider, 64);
        }

        if (!string.IsNullOrWhiteSpace(externalId))
        {
            ExternalId = CustomerEvent.Trim(externalId, 128);
        }

        ErrorCode = CustomerEvent.Trim(errorCode, 64);
        UpdatedAtUtc = now;
    }
}

public sealed class CampaignExecution
{
    private CampaignExecution()
    {
    }

    public Guid Id { get; private set; }
    public Guid CampaignId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public Guid? AssignmentId { get; private set; }
    public ExecutionStatus Status { get; private set; }
    public string SkipReason { get; private set; } = string.Empty;
    public string DecisionReason { get; private set; } = string.Empty;
    public IntelChannel? Channel { get; private set; }
    public DateTime? SentAtUtc { get; private set; }
    public DateTime? ConvertedAtUtc { get; private set; }
    public Guid? OrderId { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static CampaignExecution Pending(Guid campaignId, Guid userId, DateTime now, Guid? customerId = null, Guid? assignmentId = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            AssignmentId = CustomerEvent.EmptyToNull(assignmentId),
            Status = ExecutionStatus.Pending,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

    public Result Mark(ExecutionStatus status, DateTime now, string? skipReason = null)
    {
        if (Status != ExecutionStatus.Pending)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = status;
        SkipReason = status == ExecutionStatus.Skipped
            ? CustomerEvent.Trim(skipReason, 64)
            : string.Empty;
        if (status == ExecutionStatus.Sent)
        {
            SentAtUtc = now;
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Convert(DateTime now)
    {
        if (Status != ExecutionStatus.Sent)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = ExecutionStatus.Converted;
        ConvertedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}

public sealed class JourneyRun
{
    private JourneyRun()
    {
    }

    public Guid Id { get; private set; }
    public Guid JourneyId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public JourneyRunStatus Status { get; private set; }
    public string Step { get; private set; } = "start";
    public DateTime? WaitUntilUtc { get; private set; }
    public string ContextJson { get; private set; } = "{}";
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<JourneyRun> Start(
        Guid journeyId,
        Guid userId,
        DateTime now,
        Guid? customerId = null,
        string? contextJson = null,
        DateTime? waitUntilUtc = null)
    {
        if (journeyId == Guid.Empty || userId == Guid.Empty)
        {
            return Result.Failure<JourneyRun>(MarketingIntelErrors.Invalid);
        }

        return new JourneyRun
        {
            Id = Guid.NewGuid(),
            JourneyId = journeyId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Status = JourneyRunStatus.Active,
            Step = "start",
            WaitUntilUtc = waitUntilUtc,
            ContextJson = string.IsNullOrWhiteSpace(contextJson) ? "{}" : CustomerEvent.Trim(contextJson, 4000),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Update(string? step, DateTime? waitUntilUtc, string? contextJson, Guid? customerId, DateTime now)
    {
        Step = CustomerEvent.Trim(step, 64);
        if (string.IsNullOrWhiteSpace(Step))
        {
            Step = "start";
        }

        WaitUntilUtc = waitUntilUtc;
        ContextJson = string.IsNullOrWhiteSpace(contextJson) ? "{}" : CustomerEvent.Trim(contextJson, 4000);
        CustomerId = CustomerEvent.EmptyToNull(customerId);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Advance(string? step, DateTime now)
    {
        if (Status is not (JourneyRunStatus.Active or JourneyRunStatus.Waiting))
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Step = CustomerEvent.Trim(step, 64);
        if (string.IsNullOrWhiteSpace(Step))
        {
            Step = "start";
        }

        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Complete(DateTime now) => Finish(JourneyRunStatus.Completed, now);

    public Result Cancel(DateTime now) => Finish(JourneyRunStatus.Cancelled, now);

    private Result Finish(JourneyRunStatus status, DateTime now)
    {
        if (Status is not (JourneyRunStatus.Active or JourneyRunStatus.Waiting))
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = status;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}

public sealed class IntelAuditLog
{
    private IntelAuditLog()
    {
    }

    public Guid Id { get; private set; }
    public Guid? ActorId { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string Subject { get; private set; } = string.Empty;
    public string ObjectType { get; private set; } = string.Empty;
    public string ObjectId { get; private set; } = string.Empty;
    public string DetailJson { get; private set; } = "{}";
    public DateTime OccurredAtUtc { get; private set; }

    public static IntelAuditLog Record(Guid? actorId, string action, string? subject, DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            ActorId = CustomerEvent.EmptyToNull(actorId),
            Action = CustomerEvent.Trim(action, 80),
            Subject = CustomerEvent.Trim(subject, 200),
            ObjectType = CustomerEvent.Trim(action, 64),
            ObjectId = CustomerEvent.Trim(subject, 64),
            DetailJson = "{}",
            OccurredAtUtc = now
        };
}

public sealed class CustomerFeatureSnapshot
{
    private CustomerFeatureSnapshot()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string Version { get; private set; } = "v1";
    public string ValuesJson { get; private set; } = "{}";
    public DateTime SnapshotAtUtc { get; private set; }

    public static Result<CustomerFeatureSnapshot> Capture(Guid userId, string? version, string? valuesJson, DateTime now, Guid? customerId = null)
    {
        if (userId == Guid.Empty)
        {
            return Result.Failure<CustomerFeatureSnapshot>(MarketingIntelErrors.Invalid);
        }

        return new CustomerFeatureSnapshot
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Version = CustomerEvent.Trim(string.IsNullOrWhiteSpace(version) ? "v1" : version, 32),
            ValuesJson = string.IsNullOrWhiteSpace(valuesJson) ? "{}" : valuesJson.Trim(),
            SnapshotAtUtc = now
        };
    }

    public Result Update(string? version, string? valuesJson, Guid? customerId)
    {
        Version = CustomerEvent.Trim(string.IsNullOrWhiteSpace(version) ? Version : version, 32);
        if (!string.IsNullOrWhiteSpace(valuesJson))
        {
            ValuesJson = valuesJson.Trim();
        }

        CustomerId = customerId is null ? CustomerId : CustomerEvent.EmptyToNull(customerId);
        return Result.Success();
    }
}

public sealed record SegmentPreview(
    int Count,
    IReadOnlyList<Guid> SampleUserIds,
    IReadOnlyList<string> ExclusionNotes,
    IReadOnlyList<Guid> UserIds);

public static class CampaignSendGates
{
    public const string Control = "control";
    public const string Blacklist = "blacklist";
    public const string NoConsent = "no_consent";
    public const string ScoreThreshold = "score_threshold";
    public const string OutOfStock = "out_of_stock";
    public const string BudgetExhausted = "budget_exhausted";
    public const string FrequencyCap = "frequency_cap";
    public const string KillSwitch = "kill_switch";
    public const string NotScheduled = "not_scheduled_yet";

    public static string? EvaluateSkipReason(
        bool isControl,
        bool blacklisted,
        bool hasMarketingConsent,
        decimal? minChurnScore,
        decimal? churnScore,
        decimal? minPropensityScore,
        decimal? propensityScore,
        bool inStock,
        decimal? budgetLimit,
        decimal budgetSpent,
        decimal costPerMessage,
        int recentDeliveryCount,
        int frequencyCapCount,
        bool killSwitch)
    {
        if (isControl)
        {
            return Control;
        }

        if (blacklisted)
        {
            return Blacklist;
        }

        if (!hasMarketingConsent)
        {
            return NoConsent;
        }

        if (BelowThreshold(minChurnScore, churnScore) || BelowThreshold(minPropensityScore, propensityScore))
        {
            return ScoreThreshold;
        }

        if (!inStock)
        {
            return OutOfStock;
        }

        if (budgetLimit is decimal limit && budgetSpent + costPerMessage > limit)
        {
            return BudgetExhausted;
        }

        if (frequencyCapCount > 0 && recentDeliveryCount >= frequencyCapCount)
        {
            return FrequencyCap;
        }

        if (killSwitch)
        {
            return KillSwitch;
        }

        return null;
    }

    private static bool BelowThreshold(decimal? minimum, decimal? score) =>
        minimum is decimal min && (score is null || score < min);
}
