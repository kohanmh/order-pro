using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Opportunities.Queries.SearchOpportunities;

public sealed record SearchOpportunitiesQuery(string? Search, int Limit, string? Cursor)
    : IQuery<SearchOpportunitiesResponse>;
