namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.Search;

public sealed record SearchJourneyRunsResponse(
    IReadOnlyList<SearchJourneyRunResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchJourneyRunResponse(Guid Id, string Name);
