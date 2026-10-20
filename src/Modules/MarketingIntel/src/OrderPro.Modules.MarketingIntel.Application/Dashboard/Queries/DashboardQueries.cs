using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries;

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
