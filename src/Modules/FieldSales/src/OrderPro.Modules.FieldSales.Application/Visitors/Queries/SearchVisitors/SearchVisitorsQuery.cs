using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.Visitors.Queries.SearchVisitors;

public sealed record SearchVisitorsQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor,
    string AccessToken = "") : IQuery<SearchVisitorsResponse>;
