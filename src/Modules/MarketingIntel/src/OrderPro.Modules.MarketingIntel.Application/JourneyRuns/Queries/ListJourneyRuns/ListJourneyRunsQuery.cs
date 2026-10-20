using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;

public sealed record ListJourneyRunsQuery : IQuery<IReadOnlyList<ListedJourneyRun>>;
