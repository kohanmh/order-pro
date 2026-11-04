using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Dashboard.Queries.IntelDashboards;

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
