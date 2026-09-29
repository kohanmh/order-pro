using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Queries;

public sealed record ListedEvent(Guid Id, string Name, Guid? CustomerId, Guid? UserId, DateTime OccurredAtUtc);
public sealed record ListEventsQuery(int Take) : IQuery<IReadOnlyList<ListedEvent>>;

internal sealed class ListEventsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListEventsQuery, IReadOnlyList<ListedEvent>>
{
    public async Task<Result<IReadOnlyList<ListedEvent>>> Handle(ListEventsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<CustomerEvent> rows = await store.ListEventsAsync(request.Take, cancellationToken);
        return rows.Select(item => new ListedEvent(item.Id, item.Name, item.CustomerId, item.UserId, item.OccurredAtUtc)).ToArray();
    }
}

public sealed record ListedConsent(Guid Id, Guid? UserId, string Destination, string Channel, string Decision, DateTime RecordedAtUtc);
public sealed record ListConsentsQuery(int Take) : IQuery<IReadOnlyList<ListedConsent>>;

internal sealed class ListConsentsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListConsentsQuery, IReadOnlyList<ListedConsent>>
{
    public async Task<Result<IReadOnlyList<ListedConsent>>> Handle(ListConsentsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<ConsentRecord> rows = await store.ListConsentsAsync(request.Take, cancellationToken);
        return rows.Select(item => new ListedConsent(item.Id, item.UserId, item.Destination, item.Channel.ToString(), item.Decision.ToString(), item.RecordedAtUtc)).ToArray();
    }
}

public sealed record ListedSegment(Guid Id, string Name, DateTime CreatedAtUtc);
public sealed record ListSegmentsQuery : IQuery<IReadOnlyList<ListedSegment>>;

internal sealed class ListSegmentsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListSegmentsQuery, IReadOnlyList<ListedSegment>>
{
    public async Task<Result<IReadOnlyList<ListedSegment>>> Handle(ListSegmentsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<SegmentDefinition> rows = await store.ListSegmentsAsync(cancellationToken);
        return rows.Select(item => new ListedSegment(item.Id, item.Name, item.CreatedAtUtc)).ToArray();
    }
}

public sealed record ListedCampaign(Guid Id, string Title, string Channel, string Status, DateTime UpdatedAtUtc);
public sealed record ListCampaignsQuery : IQuery<IReadOnlyList<ListedCampaign>>;

internal sealed class ListCampaignsQueryHandler(IMarketingIntelRepository store) : IQueryHandler<ListCampaignsQuery, IReadOnlyList<ListedCampaign>>
{
    public async Task<Result<IReadOnlyList<ListedCampaign>>> Handle(ListCampaignsQuery request, CancellationToken cancellationToken)
    {
        IReadOnlyList<IntelCampaign> rows = await store.ListCampaignsAsync(cancellationToken);
        return rows.Select(item => new ListedCampaign(item.Id, item.Title, item.Channel.ToString(), item.Status.ToString(), item.UpdatedAtUtc)).ToArray();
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
            consents.Select(item => new ListedConsent(item.Id, item.UserId, item.Destination, item.Channel.ToString(), item.Decision.ToString(), item.RecordedAtUtc)).ToArray(),
            scores.Select(item => new ListedScore(item.ScoreName, item.Value, item.ComputedAtUtc)).ToArray(),
            segments);
    }
}
