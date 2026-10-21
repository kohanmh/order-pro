using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.Search;

public sealed record SearchJourneyRunsQuery(string? Search, bool All, int Limit, string? Cursor)
    : IQuery<SearchJourneyRunsResponse>;
