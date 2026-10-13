using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Queries;

public sealed record ListedEvent(Guid Id, string Name, Guid? CustomerId, Guid? UserId, DateTime OccurredAtUtc);
public sealed record ListEventsQuery(int Take, string? EventType = null) : IQuery<IReadOnlyList<ListedEvent>>;

internal sealed class ListEventsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListEventsQuery, IReadOnlyList<ListedEvent>>
{
    public async Task<Result<IReadOnlyList<ListedEvent>>> Handle(ListEventsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<CustomerEvent> rows = await store.ListEventsAsync(request.Take, cancellationToken);
        string? type = string.IsNullOrWhiteSpace(request.EventType) ? null : request.EventType.Trim();
        IEnumerable<CustomerEvent> filtered = type is null
            ? rows
            : rows.Where(item => string.Equals(item.Name, type, StringComparison.OrdinalIgnoreCase));
        return filtered.Select(item => new ListedEvent(item.Id, item.Name, item.CustomerId, item.UserId, item.OccurredAtUtc)).ToArray();
    }
}

public sealed record ListedConsent(
    Guid Id,
    Guid? UserId,
    string Destination,
    string Purpose,
    string Channel,
    string Decision,
    DateTime RecordedAtUtc,
    DateTime? GrantedAtUtc,
    DateTime? RevokedAtUtc);
public sealed record ListConsentsQuery(int Take) : IQuery<IReadOnlyList<ListedConsent>>;

internal sealed class ListConsentsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListConsentsQuery, IReadOnlyList<ListedConsent>>
{
    public async Task<Result<IReadOnlyList<ListedConsent>>> Handle(ListConsentsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConsentRecord> rows = await store.ListConsentsAsync(request.Take, cancellationToken);
        return rows.Select(item => new ListedConsent(
            item.Id,
            item.UserId,
            item.Destination,
            item.Purpose.ToString(),
            item.Channel.ToString(),
            item.Decision.ToString(),
            item.RecordedAtUtc,
            item.GrantedAtUtc,
            item.RevokedAtUtc)).ToArray();
    }
}

public sealed record ListSegmentMembersQuery(Guid SegmentId) : IQuery<IReadOnlyList<Guid>>;

internal sealed class ListSegmentMembersQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListSegmentMembersQuery, IReadOnlyList<Guid>>
{
    public async Task<Result<IReadOnlyList<Guid>>> Handle(ListSegmentMembersQuery request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await store.GetSegmentAsync(request.SegmentId, cancellationToken);
        if (segment is null)
        {
            return Result.Failure<IReadOnlyList<Guid>>(MarketingIntelErrors.NotFound);
        }

        return (await store.GetMemberIdsAsync(request.SegmentId, cancellationToken)).ToArray();
    }
}

public sealed record ListedSegment(Guid Id, string Name, string QueryDefinition, DateTime CreatedAtUtc);
public sealed record ListSegmentsQuery : IQuery<IReadOnlyList<ListedSegment>>;

internal sealed class ListSegmentsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListSegmentsQuery, IReadOnlyList<ListedSegment>>
{
    public async Task<Result<IReadOnlyList<ListedSegment>>> Handle(ListSegmentsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SegmentDefinition> rows = await store.ListSegmentsAsync(cancellationToken);
        return rows.Select(item => new ListedSegment(item.Id, item.Name, item.RuleJson, item.CreatedAtUtc)).ToArray();
    }
}

public sealed record ListedCampaign(
    Guid Id,
    string Title,
    string Channel,
    string Status,
    DateTime UpdatedAtUtc,
    decimal? BudgetLimit,
    decimal BudgetSpent,
    decimal CostPerMessage,
    decimal? MinChurnScore,
    decimal? MinPropensityScore,
    Guid? RequireInStockProductId,
    string Hypothesis,
    DateTime? ScheduledAtUtc,
    string KpiName,
    int ConversionWindowDays,
    string ScenarioType);
public sealed record ListCampaignsQuery : IQuery<IReadOnlyList<ListedCampaign>>;

internal sealed class ListCampaignsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListCampaignsQuery, IReadOnlyList<ListedCampaign>>
{
    public async Task<Result<IReadOnlyList<ListedCampaign>>> Handle(ListCampaignsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IntelCampaign> rows = await store.ListCampaignsAsync(cancellationToken);
        return rows.Select(IntelReadMaps.MapCampaign).ToArray();
    }
}

public sealed record ListedBlacklist(Guid Id, Guid? UserId, string Destination, string Reason, bool IsActive);
public sealed record ListBlacklistQuery : IQuery<IReadOnlyList<ListedBlacklist>>;

internal sealed class ListBlacklistQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListBlacklistQuery, IReadOnlyList<ListedBlacklist>>
{
    public async Task<Result<IReadOnlyList<ListedBlacklist>>> Handle(ListBlacklistQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<BlacklistEntry> rows = await store.ListBlacklistAsync(cancellationToken);
        return rows.Select(item => new ListedBlacklist(item.Id, item.UserId, item.Destination, item.Reason, item.IsActive)).ToArray();
    }
}

public sealed record ListedName(Guid Id, string Name);
public sealed record ListJourneysQuery : IQuery<IReadOnlyList<ListedName>>;
public sealed record ListExperimentsQuery : IQuery<IReadOnlyList<ListedName>>;

internal sealed class ListJourneysQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListJourneysQuery, IReadOnlyList<ListedName>>
{
    public async Task<Result<IReadOnlyList<ListedName>>> Handle(ListJourneysQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<JourneyDefinition> rows = await store.ListJourneysAsync(cancellationToken);
        return rows.Select(item => new ListedName(item.Id, item.Name)).ToArray();
    }
}

internal sealed class ListExperimentsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListExperimentsQuery, IReadOnlyList<ListedName>>
{
    public async Task<Result<IReadOnlyList<ListedName>>> Handle(ListExperimentsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ExperimentDefinition> rows = await store.ListExperimentsAsync(cancellationToken);
        return rows.Select(item => new ListedName(item.Id, item.Name)).ToArray();
    }
}

public sealed record ListedKillSwitch(string Scope, bool IsBlocked, DateTime UpdatedAtUtc);
public sealed record ListKillSwitchesQuery : IQuery<IReadOnlyList<ListedKillSwitch>>;

internal sealed class ListKillSwitchesQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListKillSwitchesQuery, IReadOnlyList<ListedKillSwitch>>
{
    public async Task<Result<IReadOnlyList<ListedKillSwitch>>> Handle(ListKillSwitchesQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<KillSwitch> rows = await store.GetKillSwitchesAsync(cancellationToken);
        return rows.Select(item => new ListedKillSwitch(item.Scope.ToString(), item.IsBlocked, item.UpdatedAtUtc)).ToArray();
    }
}

public sealed record ListedScore(string ScoreName, decimal Value, DateTime ComputedAtUtc);
public sealed record Customer360(IReadOnlyList<ListedEvent> Events, IReadOnlyList<ListedConsent> Consents, IReadOnlyList<ListedScore> Scores, IReadOnlyList<Guid> SegmentIds);
public sealed record GetCustomer360Query(Guid UserId) : IQuery<Customer360>;

internal sealed class GetCustomer360QueryHandler(IMarketingIntelRepository store) : IQueryHandler<GetCustomer360Query, Customer360>
{
    public async Task<Result<Customer360>> Handle(GetCustomer360Query request, CancellationToken cancellationToken)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure<Customer360>(MarketingIntelErrors.Invalid);
        }

        IReadOnlyList<CustomerEvent> events = await store.ListEventsForUserAsync(request.UserId, 50, cancellationToken);
        IReadOnlyList<ConsentRecord> consents = await store.ListConsentsForUserAsync(request.UserId, cancellationToken);
        IReadOnlyList<CustomerScore> scores = await store.ListScoresForUserAsync(request.UserId, cancellationToken);
        IReadOnlyList<Guid> segments = await store.ListSegmentIdsForUserAsync(request.UserId, cancellationToken);
        return new Customer360(
            events.Select(item => new ListedEvent(item.Id, item.Name, item.CustomerId, item.UserId, item.OccurredAtUtc)).ToArray(),
            consents.Select(item => new ListedConsent(
                item.Id,
                item.UserId,
                item.Destination,
                item.Purpose.ToString(),
                item.Channel.ToString(),
                item.Decision.ToString(),
                item.RecordedAtUtc,
                item.GrantedAtUtc,
                item.RevokedAtUtc)).ToArray(),
            scores.Select(item => new ListedScore(item.ScoreName, item.Value, item.ComputedAtUtc)).ToArray(),
            segments);
    }
}

public sealed record ListedWebhook(Guid Id, string Name, string Destination, bool IsActive);
public sealed record ListWebhooksQuery : IQuery<IReadOnlyList<ListedWebhook>>;

internal sealed class ListWebhooksQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListWebhooksQuery, IReadOnlyList<ListedWebhook>>
{
    public async Task<Result<IReadOnlyList<ListedWebhook>>> Handle(ListWebhooksQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<OutboundWebhook> rows = await store.ListWebhooksAsync(cancellationToken);
        return rows.Select(item => new ListedWebhook(item.Id, item.Name, item.Url, item.IsActive)).ToArray();
    }
}

public sealed record ListedDraft(
    Guid Id,
    Guid CampaignId,
    string Title,
    DateTime CreatedAtUtc,
    bool Approved,
    Guid? ApprovedBy,
    DateTime? ApprovedAtUtc);
public sealed record ListContentDraftsQuery(Guid CampaignId) : IQuery<IReadOnlyList<ListedDraft>>;

internal sealed class ListContentDraftsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListContentDraftsQuery, IReadOnlyList<ListedDraft>>
{
    public async Task<Result<IReadOnlyList<ListedDraft>>> Handle(ListContentDraftsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ContentDraft> rows = await store.ListDraftsAsync(request.CampaignId, cancellationToken);
        return rows.Select(IntelReadMaps.MapDraft).ToArray();
    }
}

public sealed record ListedAudit(Guid Id, Guid? ActorId, string Action, string Subject, DateTime OccurredAtUtc);
public sealed record ListAuditQuery(int Take) : IQuery<IReadOnlyList<ListedAudit>>;

internal sealed class ListAuditQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListAuditQuery, IReadOnlyList<ListedAudit>>
{
    public async Task<Result<IReadOnlyList<ListedAudit>>> Handle(ListAuditQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IntelAuditLog> rows = await store.ListAuditAsync(request.Take, cancellationToken);
        return rows.Select(item => new ListedAudit(item.Id, item.ActorId, item.Action, item.Subject, item.OccurredAtUtc)).ToArray();
    }
}

public sealed record ListScoreModelsQuery : IQuery<IReadOnlyList<string>>;

internal sealed class ListScoreModelsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListScoreModelsQuery, IReadOnlyList<string>>
{
    public async Task<Result<IReadOnlyList<string>>> Handle(ListScoreModelsQuery request, CancellationToken cancellationToken) =>
        (await store.ListScoreNamesAsync(cancellationToken)).ToArray();
}

public sealed record ListedJourneyRun(Guid Id, Guid JourneyId, Guid UserId, string Status, string Step);
public sealed record ListJourneyRunsQuery : IQuery<IReadOnlyList<ListedJourneyRun>>;

internal sealed class ListJourneyRunsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListJourneyRunsQuery, IReadOnlyList<ListedJourneyRun>>
{
    public async Task<Result<IReadOnlyList<ListedJourneyRun>>> Handle(ListJourneyRunsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<JourneyRun> rows = await store.ListJourneyRunsAsync(cancellationToken);
        return rows.Select(item => new ListedJourneyRun(item.Id, item.JourneyId, item.UserId, item.Status.ToString(), item.Step)).ToArray();
    }
}

public sealed record CampaignLanding(Guid Id, string LandingPath);
public sealed record GetCampaignLandingQuery(Guid Id) : IQuery<CampaignLanding>;

internal sealed class GetCampaignLandingQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<GetCampaignLandingQuery, CampaignLanding>
{
    public async Task<Result<CampaignLanding>> Handle(GetCampaignLandingQuery request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
        return campaign is null
            ? Result.Failure<CampaignLanding>(MarketingIntelErrors.NotFound)
            : new CampaignLanding(campaign.Id, campaign.LandingUrl);
    }
}

public sealed record CampaignDetail(
    Guid Id,
    string Title,
    string Objective,
    string Channel,
    string Status,
    Guid? SegmentId,
    string MessageTitle,
    string MessageBody,
    DateTime UpdatedAtUtc,
    decimal? BudgetLimit,
    decimal BudgetSpent,
    decimal CostPerMessage,
    decimal? MinChurnScore,
    decimal? MinPropensityScore,
    Guid? RequireInStockProductId,
    string Hypothesis,
    DateTime? ScheduledAtUtc,
    string KpiName,
    int ConversionWindowDays,
    string ScenarioType);
public sealed record GetCampaignQuery(Guid Id) : IQuery<CampaignDetail>;

internal sealed class GetCampaignQueryHandler(IMarketingIntelRepository store) : IQueryHandler<GetCampaignQuery, CampaignDetail>
{
    public async Task<Result<CampaignDetail>> Handle(GetCampaignQuery request, CancellationToken cancellationToken)
    {
        IntelCampaign? campaign = await store.GetCampaignAsync(request.Id, cancellationToken);
        return campaign is null
            ? Result.Failure<CampaignDetail>(MarketingIntelErrors.NotFound)
            : IntelReadMaps.MapCampaignDetail(campaign);
    }
}

public sealed record IntelDashboard(
    int Campaigns,
    int Segments,
    int Journeys,
    int Experiments,
    int Blacklist,
    int Events);
public sealed record GetIntelDashboardQuery : IQuery<IntelDashboard>;

internal sealed class GetIntelDashboardQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<GetIntelDashboardQuery, IntelDashboard>
{
    public async Task<Result<IntelDashboard>> Handle(GetIntelDashboardQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IntelCampaign> campaigns = await store.ListCampaignsAsync(cancellationToken);
        IReadOnlyList<SegmentDefinition> segments = await store.ListSegmentsAsync(cancellationToken);
        IReadOnlyList<JourneyDefinition> journeys = await store.ListJourneysAsync(cancellationToken);
        IReadOnlyList<ExperimentDefinition> experiments = await store.ListExperimentsAsync(cancellationToken);
        IReadOnlyList<BlacklistEntry> blacklist = await store.ListBlacklistAsync(cancellationToken);
        IReadOnlyList<CustomerEvent> events = await store.ListEventsAsync(50, cancellationToken);
        return new IntelDashboard(campaigns.Count, segments.Count, journeys.Count, experiments.Count, blacklist.Count, events.Count);
    }
}

public sealed record ListedScoreRow(Guid Id, Guid UserId, string ScoreName, decimal Value, DateTime ComputedAtUtc);
public sealed record ListAllScoresQuery : IQuery<IReadOnlyList<ListedScoreRow>>;

internal sealed class ListAllScoresQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListAllScoresQuery, IReadOnlyList<ListedScoreRow>>
{
    public async Task<Result<IReadOnlyList<ListedScoreRow>>> Handle(ListAllScoresQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<CustomerScore> rows = await store.ListAllScoresAsync(cancellationToken);
        return rows.Select(item => new ListedScoreRow(item.Id, item.UserId, item.ScoreName, item.Value, item.ComputedAtUtc)).ToArray();
    }
}

public sealed record TransitionExperimentCommand(Guid Id, string Action) : ICommand;

internal sealed class TransitionExperimentCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<TransitionExperimentCommand>
{
    public async Task<Result> Handle(TransitionExperimentCommand request, CancellationToken cancellationToken)
    {
        ExperimentDefinition? experiment = await store.GetExperimentAsync(request.Id, cancellationToken);
        if (experiment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result moved = experiment.Transition(request.Action);
        if (moved.IsFailure)
        {
            return moved;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record SetBlacklistActiveCommand(Guid Id, bool IsActive) : ICommand;

internal sealed class SetBlacklistActiveCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<SetBlacklistActiveCommand>
{
    public async Task<Result> Handle(SetBlacklistActiveCommand request, CancellationToken cancellationToken)
    {
        BlacklistEntry? entry = await store.GetBlacklistAsync(request.Id, cancellationToken);
        if (entry is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        if (entry.IsActive != request.IsActive)
        {
            entry.Toggle();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record GetContentDraftQuery(Guid Id) : IQuery<ListedDraft>;

internal sealed class GetContentDraftQueryHandler(IMarketingIntelRepository store) : IQueryHandler<GetContentDraftQuery, ListedDraft>
{
    public async Task<Result<ListedDraft>> Handle(GetContentDraftQuery request, CancellationToken cancellationToken)
    {
        ContentDraft? draft = await store.GetDraftAsync(request.Id, cancellationToken);
        return draft is null
            ? Result.Failure<ListedDraft>(MarketingIntelErrors.NotFound)
            : IntelReadMaps.MapDraft(draft);
    }
}

public sealed record OperationalRecord(Guid Id, string Kind, string Label, DateTime? OccurredAtUtc);
public sealed record ListOperationalRecordsQuery(string Kind) : IQuery<IReadOnlyList<OperationalRecord>>;

internal sealed class ListOperationalRecordsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListOperationalRecordsQuery, IReadOnlyList<OperationalRecord>>
{
    public async Task<Result<IReadOnlyList<OperationalRecord>>> Handle(ListOperationalRecordsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<OperationalRecord> rows = request.Kind switch
        {
            "webhooks" => (await store.ListWebhooksAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "webhooks", item.Name, item.CreatedAtUtc)).ToArray(),
            "deliveries" => (await store.ListDeliveriesAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "deliveries", item.Status.ToString(), item.UpdatedAtUtc)).ToArray(),
            "feature-snapshots" => (await store.ListAllSnapshotsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "feature-snapshots", item.Version, item.SnapshotAtUtc)).ToArray(),
            "segment-memberships" => (await store.ListAllMembershipsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "segment-memberships", item.UserId.ToString("D"), item.AddedAtUtc)).ToArray(),
            "campaign-assignments" => (await store.ListAllAssignmentsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "campaign-assignments", item.UserId.ToString("D"), item.CreatedAtUtc)).ToArray(),
            "campaign-executions" => (await store.ListExecutionsAsync(cancellationToken))
                .Select(item => new OperationalRecord(
                    item.Id,
                    "campaign-executions",
                    string.IsNullOrWhiteSpace(item.SkipReason) ? item.Status.ToString() : $"{item.Status}:{item.SkipReason}",
                    item.UpdatedAtUtc)).ToArray(),
            "content" => (await store.ListAllDraftsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "content", item.Title, item.CreatedAtUtc)).ToArray(),
            "journey-runs" => (await store.ListJourneyRunsAsync(cancellationToken))
                .Select(item => new OperationalRecord(item.Id, "journey-runs", item.Status.ToString(), item.UpdatedAtUtc)).ToArray(),
            _ => Array.Empty<OperationalRecord>()
        };

        return request.Kind is "webhooks" or "deliveries" or "feature-snapshots" or "segment-memberships"
            or "campaign-assignments" or "campaign-executions" or "content" or "journey-runs"
            ? Result.Success<IReadOnlyList<OperationalRecord>>(rows)
            : Result.Failure<IReadOnlyList<OperationalRecord>>(MarketingIntelErrors.Invalid);
    }
}

public sealed record ListedRfm(
    Guid Id,
    Guid CustomerId,
    Guid? UserId,
    int RecencyDays,
    int Frequency,
    decimal Monetary,
    int RScore,
    int FScore,
    int MScore,
    string SegmentLabel,
    DateTime ComputedAtUtc);

public sealed record ListRfmQuery : IQuery<IReadOnlyList<ListedRfm>>;

internal sealed class ListRfmQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListRfmQuery, IReadOnlyList<ListedRfm>>
{
    public async Task<Result<IReadOnlyList<ListedRfm>>> Handle(ListRfmQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<CustomerRfm> rows = await store.ListRfmAsync(cancellationToken);
        return rows.Select(item => new ListedRfm(
            item.Id,
            item.CustomerId,
            item.UserId,
            item.RecencyDays,
            item.Frequency,
            item.Monetary,
            item.RScore,
            item.FScore,
            item.MScore,
            item.SegmentLabel,
            item.ComputedAtUtc)).ToArray();
    }
}

public sealed record ListedModel(
    Guid Id,
    string Name,
    string Version,
    string Status,
    string MetricsJson,
    string FeatureSchemaJson,
    Guid? OwnerId,
    string Notes,
    DateTime CreatedAtUtc);

public sealed record ListModelsQuery : IQuery<IReadOnlyList<ListedModel>>;

internal sealed class ListModelsQueryHandler(IMarketingIntelRepository store)
    : IQueryHandler<ListModelsQuery, IReadOnlyList<ListedModel>>
{
    public async Task<Result<IReadOnlyList<ListedModel>>> Handle(ListModelsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ModelRegistry> rows = await store.ListModelsAsync(cancellationToken);
        return rows.Select(item => new ListedModel(
            item.Id,
            item.Name,
            item.Version,
            item.Status,
            item.MetricsJson,
            item.FeatureSchemaJson,
            item.OwnerId,
            item.Notes,
            item.CreatedAtUtc)).ToArray();
    }
}

public sealed record GetWebhookQuery(Guid Id) : IQuery<ListedWebhook>;

internal sealed class GetWebhookQueryHandler(IMarketingIntelRepository store) : IQueryHandler<GetWebhookQuery, ListedWebhook>
{
    public async Task<Result<ListedWebhook>> Handle(GetWebhookQuery request, CancellationToken cancellationToken)
    {
        OutboundWebhook? webhook = await store.GetWebhookAsync(request.Id, cancellationToken);
        return webhook is null
            ? Result.Failure<ListedWebhook>(MarketingIntelErrors.NotFound)
            : new ListedWebhook(webhook.Id, webhook.Name, webhook.Url, webhook.IsActive);
    }
}

internal static class IntelReadMaps
{
    public static ListedCampaign MapCampaign(IntelCampaign campaign) =>
        new(
            campaign.Id,
            campaign.Title,
            campaign.Channel.ToString(),
            campaign.Status.ToString(),
            campaign.UpdatedAtUtc,
            campaign.BudgetLimit,
            campaign.BudgetSpent,
            campaign.CostPerMessage,
            campaign.MinChurnScore,
            campaign.MinPropensityScore,
            campaign.RequireInStockProductId,
            campaign.Hypothesis,
            campaign.ScheduledAtUtc,
            campaign.KpiName,
            campaign.ConversionWindowDays,
            campaign.ScenarioType);

    public static CampaignDetail MapCampaignDetail(IntelCampaign campaign) =>
        new(
            campaign.Id,
            campaign.Title,
            campaign.Objective,
            campaign.Channel.ToString(),
            campaign.Status.ToString(),
            campaign.SegmentId,
            campaign.MessageTitle,
            campaign.MessageBody,
            campaign.UpdatedAtUtc,
            campaign.BudgetLimit,
            campaign.BudgetSpent,
            campaign.CostPerMessage,
            campaign.MinChurnScore,
            campaign.MinPropensityScore,
            campaign.RequireInStockProductId,
            campaign.Hypothesis,
            campaign.ScheduledAtUtc,
            campaign.KpiName,
            campaign.ConversionWindowDays,
            campaign.ScenarioType);

    public static ListedDraft MapDraft(ContentDraft draft) =>
        new(draft.Id, draft.CampaignId, draft.Title, draft.CreatedAtUtc, draft.Approved, draft.ApprovedBy, draft.ApprovedAtUtc);
}
