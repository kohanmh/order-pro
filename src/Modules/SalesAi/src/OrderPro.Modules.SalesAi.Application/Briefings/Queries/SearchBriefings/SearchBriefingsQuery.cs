using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings;

public sealed record SearchBriefingsQuery(string? Search, int Limit, string? Cursor)
    : IQuery<SearchBriefingsResponse>;
