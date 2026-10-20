using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries.SearchAdminSegments;

public sealed record SearchAdminSegmentsQuery(string? Search, bool All, int Limit, string? Cursor)
    : IQuery<SearchAdminSegmentsResponse>;
