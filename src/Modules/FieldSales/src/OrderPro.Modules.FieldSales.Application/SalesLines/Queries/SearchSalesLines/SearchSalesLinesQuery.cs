using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesLines.Queries.SearchSalesLines;

public sealed record SearchSalesLinesQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor) : IQuery<SearchSalesLinesResponse>;
