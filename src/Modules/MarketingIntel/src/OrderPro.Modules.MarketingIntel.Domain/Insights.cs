using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain;

public sealed class JourneyDefinition
{
    private JourneyDefinition()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string DefinitionJson { get; private set; } = "{}";
    public JourneyTriggerType TriggerType { get; private set; }
    public Guid? LinkedCampaignId { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<JourneyDefinition> Create(string name, string? definitionJson, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<JourneyDefinition>(MarketingIntelErrors.Invalid);
        }

        return new JourneyDefinition
        {
            Id = Guid.NewGuid(),
            Name = normalized,
            DefinitionJson = string.IsNullOrWhiteSpace(definitionJson) ? "{}" : definitionJson.Trim(),
            TriggerType = JourneyTriggerType.SegmentEnter,
            IsActive = true,
            CreatedAtUtc = now
        };
    }

    public Result Update(string name, string? definitionJson, bool isActive)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Name = normalized;
        DefinitionJson = string.IsNullOrWhiteSpace(definitionJson) ? "{}" : definitionJson.Trim();
        IsActive = isActive;
        return Result.Success();
    }
}

public sealed class ExperimentDefinition
{
    private ExperimentDefinition()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public Guid? CampaignId { get; private set; }
    public string Hypothesis { get; private set; } = string.Empty;
    public string Status { get; private set; } = "draft";
    public string PrimaryMetric { get; private set; } = string.Empty;
    public string GuardrailMetric { get; private set; } = string.Empty;
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ExperimentDefinition> Create(string name, string? hypothesis, DateTime now)
    {
        string normalized = (name ?? string.Empty).Trim();
        if (normalized.Length is 0 or > 200)
        {
            return Result.Failure<ExperimentDefinition>(MarketingIntelErrors.Invalid);
        }

        return new ExperimentDefinition
        {
            Id = Guid.NewGuid(),
            Name = normalized,
            Hypothesis = CustomerEvent.Trim(hypothesis, 500),
            Status = "draft",
            PrimaryMetric = string.Empty,
            GuardrailMetric = string.Empty,
            CreatedAtUtc = now
        };
    }

    public Result Transition(string action)
    {
        string next = (action ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "start" => "running",
            "stop" => "stopped",
            "complete" => "completed",
            "archive" => "archived",
            _ => string.Empty
        };
        if (next.Length == 0)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = next;
        return Result.Success();
    }
}

public sealed class CustomerScore
{
    private CustomerScore()
    {
    }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string ScoreName { get; private set; } = string.Empty;
    public decimal Value { get; private set; }
    public string Label { get; private set; } = string.Empty;
    public DateTime ComputedAtUtc { get; private set; }

    public static Result<CustomerScore> Record(Guid userId, string scoreName, decimal value, DateTime now, Guid? customerId = null, string? label = null)
    {
        string name = (scoreName ?? string.Empty).Trim();
        if (userId == Guid.Empty || name.Length is 0 or > 64)
        {
            return Result.Failure<CustomerScore>(MarketingIntelErrors.Invalid);
        }

        return new CustomerScore
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CustomerId = CustomerEvent.EmptyToNull(customerId),
            ScoreName = name,
            Value = value,
            Label = CustomerEvent.Trim(label, 64),
            ComputedAtUtc = now
        };
    }

    public void Replace(decimal value, DateTime now)
    {
        Value = value;
        ComputedAtUtc = now;
    }
}

public sealed class CustomerRfm
{
    private CustomerRfm()
    {
    }

    public Guid Id { get; private set; }
    public Guid CustomerId { get; private set; }
    public Guid? UserId { get; private set; }
    public int RecencyDays { get; private set; }
    public int Frequency { get; private set; }
    public decimal Monetary { get; private set; }
    public int RScore { get; private set; }
    public int FScore { get; private set; }
    public int MScore { get; private set; }
    public string SegmentLabel { get; private set; } = string.Empty;
    public DateTime ComputedAtUtc { get; private set; }

    public static CustomerRfm Create(
        Guid customerId,
        Guid? userId,
        int recencyDays,
        int frequency,
        decimal monetary,
        int rScore,
        int fScore,
        int mScore,
        string segmentLabel,
        DateTime now) =>
        new()
        {
            Id = Guid.NewGuid(),
            CustomerId = customerId,
            UserId = CustomerEvent.EmptyToNull(userId),
            RecencyDays = recencyDays,
            Frequency = frequency,
            Monetary = monetary,
            RScore = rScore,
            FScore = fScore,
            MScore = mScore,
            SegmentLabel = CustomerEvent.Trim(segmentLabel, 32),
            ComputedAtUtc = now
        };
}

public sealed record RfmOrderStat(
    Guid CustomerId,
    Guid? UserId,
    int Frequency,
    long MonetaryMinorUnits,
    DateTime LastOrderAtUtc);

public static class RfmScoring
{
    public const int WindowDays = 365;

    public static IReadOnlyList<CustomerRfm> Compute(IReadOnlyList<RfmOrderStat> stats, DateTime now)
    {
        if (stats.Count == 0)
        {
            return [];
        }

        decimal[] recency = new decimal[stats.Count];
        decimal[] frequency = new decimal[stats.Count];
        decimal[] monetary = new decimal[stats.Count];
        for (int i = 0; i < stats.Count; i++)
        {
            RfmOrderStat row = stats[i];
            recency[i] = RecencyDays(row.LastOrderAtUtc, now);
            frequency[i] = row.Frequency;
            monetary[i] = row.MonetaryMinorUnits / 100m;
        }

        int[] rScores = QuintileScores(recency, higherIsBetter: false);
        int[] fScores = QuintileScores(frequency, higherIsBetter: true);
        int[] mScores = QuintileScores(monetary, higherIsBetter: true);
        var rows = new CustomerRfm[stats.Count];
        for (int i = 0; i < stats.Count; i++)
        {
            int recencyDays = (int)recency[i];
            int freq = stats[i].Frequency;
            rows[i] = CustomerRfm.Create(
                stats[i].CustomerId,
                stats[i].UserId,
                recencyDays,
                freq,
                monetary[i],
                rScores[i],
                fScores[i],
                mScores[i],
                SegmentLabel(rScores[i], fScores[i], mScores[i], freq),
                now);
        }

        return rows;
    }

    public static string SegmentLabel(int rScore, int fScore, int mScore, int frequency)
    {
        if (frequency <= 1 && rScore >= 4)
        {
            return "New";
        }

        if (rScore >= 4 && fScore >= 4 && mScore >= 4)
        {
            return "Champions";
        }

        if (fScore >= 3 && rScore >= 3)
        {
            return "Loyal";
        }

        if (rScore <= 2 && fScore >= 3)
        {
            return "AtRisk";
        }

        if (rScore <= 2 && fScore <= 2)
        {
            return "Hibernating";
        }

        if (mScore >= 4)
        {
            return "BigSpenders";
        }

        return "Potential";
    }

    public static int RecencyDays(DateTime? lastOrderAtUtc, DateTime now)
    {
        if (lastOrderAtUtc is not DateTime last)
        {
            return 366;
        }

        int days = (int)(now.Date - last.Date).TotalDays;
        return days < 0 ? 0 : days;
    }

    private static int[] QuintileScores(decimal[] values, bool higherIsBetter)
    {
        int n = values.Length;
        int[] scores = new int[n];
        if (n == 0)
        {
            return scores;
        }

        (decimal value, int index)[] ranked = higherIsBetter
            ? values.Select((value, index) => (value, index)).OrderByDescending(item => item.value).ThenBy(item => item.index).ToArray()
            : values.Select((value, index) => (value, index)).OrderBy(item => item.value).ThenBy(item => item.index).ToArray();
        for (int idx = 0; idx < n; idx++)
        {
            int score = (int)((n - idx) / (decimal)n * 5m);
            if (score < 1)
            {
                score = 1;
            }

            if (score > 5)
            {
                score = 5;
            }

            scores[ranked[idx].index] = score;
        }

        return scores;
    }
}

public sealed class ModelRegistry
{
    private ModelRegistry()
    {
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Version { get; private set; } = string.Empty;
    public string Status { get; private set; } = "draft";
    public string MetricsJson { get; private set; } = "{}";
    public string FeatureSchemaJson { get; private set; } = "{}";
    public Guid? OwnerId { get; private set; }
    public string Notes { get; private set; } = string.Empty;
    public byte[] RowVersion { get; private set; } = [];
    public DateTime CreatedAtUtc { get; private set; }

    public static Result<ModelRegistry> Register(
        string name,
        string version,
        string? metricsJson,
        string? featureSchemaJson,
        Guid? ownerId,
        string? notes,
        DateTime now)
    {
        string normalizedName = (name ?? string.Empty).Trim();
        string normalizedVersion = (version ?? string.Empty).Trim();
        if (normalizedName.Length is 0 or > 120 || normalizedVersion.Length is 0 or > 32)
        {
            return Result.Failure<ModelRegistry>(MarketingIntelErrors.Invalid);
        }

        return new ModelRegistry
        {
            Id = Guid.NewGuid(),
            Name = normalizedName,
            Version = normalizedVersion,
            Status = "draft",
            MetricsJson = string.IsNullOrWhiteSpace(metricsJson) ? "{}" : metricsJson.Trim(),
            FeatureSchemaJson = string.IsNullOrWhiteSpace(featureSchemaJson) ? "{}" : featureSchemaJson.Trim(),
            OwnerId = CustomerEvent.EmptyToNull(ownerId),
            Notes = CustomerEvent.Trim(notes, 500),
            CreatedAtUtc = now
        };
    }

    public Result Transition(string? nextStatus)
    {
        string next = (nextStatus ?? string.Empty).Trim().ToLowerInvariant();
        bool allowed = Status switch
        {
            "draft" => next is "shadow" or "production",
            "shadow" => next is "production" or "retired",
            "production" => next == "retired",
            _ => false
        };
        if (!allowed)
        {
            return Result.Failure(MarketingIntelErrors.InvalidTransition);
        }

        Status = next;
        return Result.Success();
    }

    public Result Update(
        string name,
        string version,
        string? metricsJson,
        string? featureSchemaJson,
        Guid? ownerId,
        string? notes)
    {
        string normalizedName = (name ?? string.Empty).Trim();
        string normalizedVersion = (version ?? string.Empty).Trim();
        if (normalizedName.Length is 0 or > 120 || normalizedVersion.Length is 0 or > 32)
        {
            return Result.Failure(MarketingIntelErrors.Invalid);
        }

        Name = normalizedName;
        Version = normalizedVersion;
        MetricsJson = string.IsNullOrWhiteSpace(metricsJson) ? "{}" : metricsJson.Trim();
        FeatureSchemaJson = string.IsNullOrWhiteSpace(featureSchemaJson) ? "{}" : featureSchemaJson.Trim();
        OwnerId = CustomerEvent.EmptyToNull(ownerId);
        Notes = CustomerEvent.Trim(notes, 500);
        return Result.Success();
    }
}

public sealed record SendGate(bool Allowed, string Reason);

public interface IMarketingIntelRepository
{
    void AddEvent(CustomerEvent customerEvent);
    Task<CustomerEvent?> FindEventByKeyAsync(string eventKey, CancellationToken cancellationToken);
    void AddConsent(ConsentRecord consent);
    Task<ConsentRecord?> LatestConsentAsync(
        Guid? userId,
        string destination,
        IntelChannel channel,
        ConsentPurpose purpose,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<KillSwitch>> GetKillSwitchesAsync(CancellationToken cancellationToken);
    Task<KillSwitch?> GetKillSwitchAsync(KillScope scope, CancellationToken cancellationToken);
    void AddKillSwitch(KillSwitch killSwitch);
    void AddBlacklist(BlacklistEntry entry);
    Task<BlacklistEntry?> GetBlacklistAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken);
    void AddSegment(SegmentDefinition segment);
    Task<SegmentDefinition?> GetSegmentAsync(Guid id, CancellationToken cancellationToken);
    void RemoveSegment(SegmentDefinition segment);
    void AddMembership(SegmentMembership membership);
    Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> GetMemberIdsAsync(Guid segmentId, CancellationToken cancellationToken);
    void AddCampaign(IntelCampaign campaign);
    Task<IntelCampaign?> GetCampaignAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken);
    void AddAssignment(CampaignAssignment assignment);
    void AddJourney(JourneyDefinition journey);
    Task<JourneyDefinition?> GetJourneyAsync(Guid id, CancellationToken cancellationToken);
    void RemoveJourney(JourneyDefinition journey);
    void AddExperiment(ExperimentDefinition experiment);
    Task<CustomerScore?> GetScoreAsync(Guid userId, string scoreName, CancellationToken cancellationToken);
    void AddScore(CustomerScore score);
    Task<IReadOnlyList<CustomerEvent>> ListEventsAsync(int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConsentRecord>> ListConsentsAsync(int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<SegmentDefinition>> ListSegmentsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<IntelCampaign>> ListCampaignsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<BlacklistEntry>> ListBlacklistAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<JourneyDefinition>> ListJourneysAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ExperimentDefinition>> ListExperimentsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerEvent>> ListEventsForUserAsync(Guid userId, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<ConsentRecord>> ListConsentsForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerScore>> ListScoresForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> ListSegmentIdsForUserAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerScore>> ListAllScoresAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> ListScoreNamesAsync(CancellationToken cancellationToken);
    void AddContentDraft(ContentDraft draft);
    Task<IReadOnlyList<ContentDraft>> ListDraftsAsync(Guid campaignId, CancellationToken cancellationToken);
    void AddWebhook(OutboundWebhook webhook);
    Task<OutboundWebhook?> GetWebhookAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<OutboundWebhook>> ListActiveWebhooksAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<OutboundWebhook>> ListWebhooksAsync(CancellationToken cancellationToken);
    void AddDeliveryLog(ChannelDeliveryLog log);
    Task<ChannelDeliveryLog?> GetDeliveryByExternalIdAsync(string externalId, CancellationToken cancellationToken);
    void AddExecution(CampaignExecution execution);
    Task<bool> ExecutionExistsAsync(Guid campaignId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignAssignment>> ListAssignmentsAsync(Guid campaignId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignExecution>> ListPendingExecutionsAsync(CancellationToken cancellationToken);
    Task<CampaignExecution?> GetExecutionAsync(Guid id, CancellationToken cancellationToken);
    void AddJourneyRun(JourneyRun run);
    Task<JourneyRun?> GetJourneyRunAsync(Guid id, CancellationToken cancellationToken);
    void RemoveJourneyRun(JourneyRun run);
    Task<IReadOnlyList<JourneyRun>> ListJourneyRunsAsync(CancellationToken cancellationToken);
    void AddAudit(IntelAuditLog log);
    Task<IReadOnlyList<IntelAuditLog>> ListAuditAsync(int take, CancellationToken cancellationToken);
    void AddFeatureSnapshot(CustomerFeatureSnapshot snapshot);
    Task<CustomerFeatureSnapshot?> GetFeatureSnapshotAsync(Guid id, CancellationToken cancellationToken);
    void RemoveFeatureSnapshot(CustomerFeatureSnapshot snapshot);
    Task<IReadOnlyList<CustomerFeatureSnapshot>> ListSnapshotsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ContentDraft>> ListAllDraftsAsync(CancellationToken cancellationToken);
    Task<ContentDraft?> GetDraftAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignExecution>> ListExecutionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignAssignment>> ListAllAssignmentsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerFeatureSnapshot>> ListAllSnapshotsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ChannelDeliveryLog>> ListDeliveriesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SegmentMembership>> ListAllMembershipsAsync(CancellationToken cancellationToken);
    Task<ExperimentDefinition?> GetExperimentAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerRfm>> ListRfmAsync(CancellationToken cancellationToken);
    void ReplaceRfm(IReadOnlyList<CustomerRfm> rows);
    Task<int> CountDeliveriesAsync(Guid userId, IntelChannel channel, DateTime sinceUtc, CancellationToken cancellationToken);
    void AddModel(ModelRegistry model);
    Task<ModelRegistry?> GetModelAsync(Guid id, CancellationToken cancellationToken);
    Task<ModelRegistry?> GetModelByNameVersionAsync(string name, string version, CancellationToken cancellationToken);
    void RemoveModel(ModelRegistry model);
    Task<IReadOnlyList<ModelRegistry>> ListModelsAsync(CancellationToken cancellationToken);
}
