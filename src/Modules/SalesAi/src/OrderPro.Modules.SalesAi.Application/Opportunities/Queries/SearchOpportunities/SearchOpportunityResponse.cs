namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.SearchOpportunities;

public sealed record SearchOpportunitiesResponse(
    IReadOnlyList<SearchOpportunityResponse> Items,
    string? NextCursor,
    bool HasNextPage);

public sealed record SearchOpportunityResponse(Guid Id, string Name);
