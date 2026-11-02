namespace OrderPro.Modules.FieldSales.Presentation.Visitors.SearchVisitors;

internal sealed record Request(
    string? Q = null,
    bool All = false,
    int? Limit = null,
    string? Cursor = null,
    Guid? SalesLineId = null);
