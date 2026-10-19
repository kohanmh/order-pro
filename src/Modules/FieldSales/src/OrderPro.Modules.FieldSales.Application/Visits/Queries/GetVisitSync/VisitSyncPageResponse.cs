using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitSync;

public sealed record VisitSyncPageResponse(
    IReadOnlyList<RouteVisitResponse> Items,
    string? NextCursor,
    bool HasMore);
