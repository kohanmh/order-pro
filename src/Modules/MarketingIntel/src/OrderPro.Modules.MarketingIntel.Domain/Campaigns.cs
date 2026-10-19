using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain;

public sealed class SegmentDefinition
{
    private SegmentDefinition()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public Guid? OwnerId { get; private set; }
    public int Version { get; private set; }
    public string RuleJson { get; private set; } = "{}";
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<SegmentDefinition> Create(string name, string? ruleJson, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<SegmentDefinition>(MarketingIntelErrors.Invalid);
        }

        return new SegmentDefinition
        {
            Id = Guid.NewGuid(),
            Name = normalized,
            Description = string.Empty,
            Version = 1,
            RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim(),
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public Result Update(string name, string? ruleJson)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Name = normalized;
        RuleJson = string.IsNullOrWhiteSpace(ruleJson) ? "{}" : ruleJson.Trim();
        Version += 1;
        return Result.Success();
    }
}

public sealed class SegmentMembership
{
    private SegmentMembership()
    {
    }

    public Guid Id { get; private set; }
    public Guid SegmentId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public DateTime AddedAtUtc { get; private set; }
    public DateTime? ValidToUtc { get; private set; }

    public static SegmentMembership Add(Guid segmentId, Guid userId, DateTime now, Guid? customerId = null, string? reason = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            SegmentId = segmentId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Reason = CustomerEvent.Trim(reason, 255),
            AddedAtUtc = now
        };
}

public sealed class IntelCampaign
{
    private IntelCampaign()
    {
    }

    public Guid Id { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Objective { get; private set; } = string.Empty;
    public IntelChannel Channel { get; private set; }
    public CampaignStatus Status { get; private set; }
    public Guid? SegmentId { get; private set; }
    public decimal ControlRate { get; private set; }
    public int FrequencyCapCount { get; private set; }
    public int FrequencyCapHours { get; private set; }
    public string MessageTitle { get; private set; } = string.Empty;
    public string MessageBody { get; private set; } = string.Empty;
    public string VariantBTitle { get; private set; } = string.Empty;
    public string VariantBBody { get; private set; } = string.Empty;
    public decimal VariantBRate { get; private set; }
    public string LandingUrl { get; private set; } = string.Empty;
    public Guid? CreatedBy { get; private set; }
    public Guid? ApprovedBy { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public bool KillRequested { get; private set; }
    public decimal? BudgetLimit { get; private set; }
    public decimal BudgetSpent { get; private set; }
    public decimal CostPerMessage { get; private set; }
    public decimal? MinChurnScore { get; private set; }
    public decimal? MinPropensityScore { get; private set; }
    public Guid? RequireInStockProductId { get; private set; }
    public string Hypothesis { get; private set; } = string.Empty;
    public DateTime? ScheduledAtUtc { get; private set; }
    public string KpiName { get; private set; } = string.Empty;
    public int ConversionWindowDays { get; private set; }
    public string ScenarioType { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    public static Result<IntelCampaign> Create(
        string title,
        string? objective,
        IntelChannel channel,
        Guid? segmentId,
        decimal controlRate,
        decimal variantBRate,
        int frequencyCapCount,
        int frequencyCapHours,
        string? messageTitle,
        string? messageBody,
        string? variantBTitle,
        string? variantBBody,
        Guid? createdBy,
        DateTime now,
        decimal? budgetLimit = null,
        decimal costPerMessage = 0,
        decimal? minChurnScore = null,
        decimal? minPropensityScore = null,
        Guid? requireInStockProductId = null,
        string? hypothesis = null,
        DateTime? scheduledAtUtc = null,
        string? kpiName = null,
        int conversionWindowDays = 14,
        string? scenarioType = null)
    {
        string normalized = (title ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200
            || controlRate is < 0 or > 1
            || variantBRate is < 0 or > 1
            || budgetLimit < 0
            || costPerMessage < 0
            || conversionWindowDays < 1)
        {
            return Result.Failure<IntelCampaign>(MarketingIntelErrors.Invalid);
        }

        return new IntelCampaign
        {
            Id = Guid.NewGuid(),
            Title = normalized,
            Objective = CustomerEvent.Trim(objective, 255),
            Channel = channel,
            Status = CampaignStatus.Draft,
            SegmentId = CustomerEvent.EmptyToNull(segmentId),
            ControlRate = controlRate,
            VariantBRate = variantBRate,
            FrequencyCapCount = frequencyCapCount < 1 ? 2 : frequencyCapCount,
            FrequencyCapHours = frequencyCapHours < 1 ? 72 : frequencyCapHours,
            MessageTitle = CustomerEvent.Trim(messageTitle, 200),
            MessageBody = messageBody ?? string.Empty,
            VariantBTitle = CustomerEvent.Trim(variantBTitle, 200),
            VariantBBody = variantBBody ?? string.Empty,
            LandingUrl = string.Empty,
            CreatedBy = CustomerEvent.EmptyToNull(createdBy),
            BudgetLimit = budgetLimit,
            BudgetSpent = 0,
            CostPerMessage = costPerMessage,
            MinChurnScore = minChurnScore,
            MinPropensityScore = minPropensityScore,
            RequireInStockProductId = CustomerEvent.EmptyToNull(requireInStockProductId),
            Hypothesis = CustomerEvent.Trim(hypothesis, 500),
            ScheduledAtUtc = scheduledAtUtc,
            KpiName = CustomerEvent.Trim(kpiName, 80),
            ConversionWindowDays = conversionWindowDays,
            ScenarioType = CustomerEvent.Trim(scenarioType, 64),
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public void RecordMessageCost() => BudgetSpent += CostPerMessage;

    public Result Submit(DateTime now) => Move(CampaignStatus.Draft, CampaignStatus.PendingApproval, now);

    public Result Approve(Guid approverId, DateTime now)
    {
        if (Status != CampaignStatus.PendingApproval || approverId == Guid.Empty)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = CampaignStatus.Approved;
        ApprovedBy = approverId;
        ApprovedAtUtc = now;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Launch(DateTime now, bool channelBlocked)
    {
        if (Status != CampaignStatus.Approved)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        if (channelBlocked || KillRequested)
        {
            return Result.Failure(MarketingIntelErrors.ChannelBlocked);
        }

        Status = CampaignStatus.Running;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result Stop(DateTime now)
    {
        if (Status is not (CampaignStatus.PendingApproval or CampaignStatus.Approved or CampaignStatus.Running))
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = CampaignStatus.Stopped;
        KillRequested = true;
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public Result UpdateDraft(
        string title,
        string? objective,
        Guid? segmentId,
        decimal controlRate,
        decimal variantBRate,
        int frequencyCapCount,
        int frequencyCapHours,
        string? messageTitle,
        string? messageBody,
        string? variantBTitle,
        string? variantBBody,
        string? landingPath,
        DateTime now,
        decimal? budgetLimit = null,
        decimal costPerMessage = 0,
        decimal? minChurnScore = null,
        decimal? minPropensityScore = null,
        Guid? requireInStockProductId = null,
        string? hypothesis = null,
        DateTime? scheduledAtUtc = null,
        string? kpiName = null,
        int conversionWindowDays = 14,
        string? scenarioType = null)
    {
        if (Status != CampaignStatus.Draft)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        string normalized = (title ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200
            || controlRate is < 0 or > 1
            || variantBRate is < 0 or > 1
            || budgetLimit < 0
            || costPerMessage < 0
            || conversionWindowDays < 1)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Title = normalized;
        Objective = CustomerEvent.Trim(objective, 255);
        SegmentId = CustomerEvent.EmptyToNull(segmentId);
        ControlRate = controlRate;
        VariantBRate = variantBRate;
        FrequencyCapCount = frequencyCapCount < 1 ? 2 : frequencyCapCount;
        FrequencyCapHours = frequencyCapHours < 1 ? 72 : frequencyCapHours;
        MessageTitle = CustomerEvent.Trim(messageTitle, 200);
        MessageBody = messageBody ?? string.Empty;
        VariantBTitle = CustomerEvent.Trim(variantBTitle, 200);
        VariantBBody = variantBBody ?? string.Empty;
        LandingUrl = CustomerEvent.Trim(landingPath, 500);
        BudgetLimit = budgetLimit;
        CostPerMessage = costPerMessage;
        MinChurnScore = minChurnScore;
        MinPropensityScore = minPropensityScore;
        RequireInStockProductId = CustomerEvent.EmptyToNull(requireInStockProductId);
        Hypothesis = CustomerEvent.Trim(hypothesis, 500);
        ScheduledAtUtc = scheduledAtUtc;
        KpiName = CustomerEvent.Trim(kpiName, 80);
        ConversionWindowDays = conversionWindowDays;
        ScenarioType = CustomerEvent.Trim(scenarioType, 64);
        UpdatedAtUtc = now;
        return Result.Success();
    }

    public AssignmentVariant ChooseVariant(Guid userId)
    {
        int controlCutoff = (int)Math.Round(ControlRate * 1000, MidpointRounding.AwayFromZero);
        return Bucket(userId) < controlCutoff ? AssignmentVariant.Control : AssignmentVariant.Treatment;
    }

    public ContentVariant ChooseContent(Guid userId, AssignmentVariant variant)
    {
        if (variant == AssignmentVariant.Control)
        {
            return ContentVariant.A;
        }

        int cutoff = (int)Math.Round(VariantBRate * 1000, MidpointRounding.AwayFromZero);
        return Bucket(userId) < cutoff ? ContentVariant.B : ContentVariant.A;
    }

    private static int Bucket(Guid userId)
    {
        byte[] bytes = userId.ToByteArray();
        int hash = 17;
        foreach (byte value in bytes)
        {
            hash = unchecked(hash * 31 + value);
        }

        return (int)((uint)hash % 1000);
    }

    private Result Move(CampaignStatus from, CampaignStatus to, DateTime now)
    {
        if (Status != from)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = to;
        UpdatedAtUtc = now;
        return Result.Success();
    }
}

public sealed class CampaignAssignment
{
    private CampaignAssignment()
    {
    }

    public Guid Id { get; private set; }
    public Guid CampaignId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public AssignmentVariant Variant { get; private set; }
    public ContentVariant Content { get; private set; }
    public string AssignmentKey { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static CampaignAssignment Create(
        Guid campaignId,
        Guid userId,
        AssignmentVariant variant,
        ContentVariant content,
        DateTime now,
        Guid? customerId = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            CampaignId = campaignId,
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            Variant = variant,
            Content = content,
            AssignmentKey = Guid.NewGuid().ToString("N"),
            CreatedAtUtc = now
        };
}
