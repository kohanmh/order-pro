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
    public string Hypothesis { get; private set; } = string.Empty;
    public string Status { get; private set; } = "draft";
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
    public string ScoreName { get; private set; } = string.Empty;
    public decimal Value { get; private set; }
    public DateTime ComputedAtUtc { get; private set; }

    public static Result<CustomerScore> Record(Guid userId, string scoreName, decimal value, DateTime now)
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
            ScoreName = name,
            Value = value,
            ComputedAtUtc = now
        };
    }

    public void Replace(decimal value, DateTime now)
    {
        Value = value;
        ComputedAtUtc = now;
    }
}

public sealed record SendGate(bool Allowed, string Reason);

public interface IMarketingIntelRepository
{
    void AddEvent(CustomerEvent customerEvent);
    Task<CustomerEvent?> FindEventByKeyAsync(string eventKey, CancellationToken cancellationToken);
    void AddConsent(ConsentRecord consent);
    Task<ConsentRecord?> LatestConsentAsync(Guid? userId, string destination, IntelChannel channel, CancellationToken cancellationToken);
    Task<IReadOnlyList<KillSwitch>> GetKillSwitchesAsync(CancellationToken cancellationToken);
    Task<KillSwitch?> GetKillSwitchAsync(KillScope scope, CancellationToken cancellationToken);
    void AddKillSwitch(KillSwitch killSwitch);
    void AddBlacklist(BlacklistEntry entry);
    Task<BlacklistEntry?> GetBlacklistAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> IsBlacklistedAsync(Guid? userId, string destination, CancellationToken cancellationToken);
    void AddSegment(SegmentDefinition segment);
    Task<SegmentDefinition?> GetSegmentAsync(Guid id, CancellationToken cancellationToken);
    void AddMembership(SegmentMembership membership);
    Task<bool> MembershipExistsAsync(Guid segmentId, Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> GetMemberIdsAsync(Guid segmentId, CancellationToken cancellationToken);
    void AddCampaign(IntelCampaign campaign);
    Task<IntelCampaign?> GetCampaignAsync(Guid id, CancellationToken cancellationToken);
    Task<bool> AssignmentExistsAsync(Guid campaignId, CancellationToken cancellationToken);
    void AddAssignment(CampaignAssignment assignment);
    void AddJourney(JourneyDefinition journey);
    Task<JourneyDefinition?> GetJourneyAsync(Guid id, CancellationToken cancellationToken);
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
    Task<IReadOnlyList<JourneyRun>> ListJourneyRunsAsync(CancellationToken cancellationToken);
    void AddAudit(IntelAuditLog log);
    Task<IReadOnlyList<IntelAuditLog>> ListAuditAsync(int take, CancellationToken cancellationToken);
    void AddFeatureSnapshot(CustomerFeatureSnapshot snapshot);
    Task<IReadOnlyList<CustomerFeatureSnapshot>> ListSnapshotsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ContentDraft>> ListAllDraftsAsync(CancellationToken cancellationToken);
    Task<ContentDraft?> GetDraftAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignExecution>> ListExecutionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CampaignAssignment>> ListAllAssignmentsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerFeatureSnapshot>> ListAllSnapshotsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ChannelDeliveryLog>> ListDeliveriesAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<SegmentMembership>> ListAllMembershipsAsync(CancellationToken cancellationToken);
    Task<ExperimentDefinition?> GetExperimentAsync(Guid id, CancellationToken cancellationToken);
}
