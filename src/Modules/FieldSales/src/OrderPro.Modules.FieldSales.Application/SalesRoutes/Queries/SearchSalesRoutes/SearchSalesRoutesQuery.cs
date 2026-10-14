using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.SalesRoutes.Queries.SearchSalesRoutes;

public sealed record SearchSalesRoutesQuery(
    string? Search,
    bool All,
    int Limit,
    string? Cursor) : IQuery<SearchSalesRoutesResponse>;
