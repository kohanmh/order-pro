using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetVisitorVisits;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetTodayPlan;

public sealed record DailyVisitSummaryResponse(
    int Total,
    int Done,
    int Remaining,
    int Ordered,
    int Unverified,
    IReadOnlyList<RouteVisitResponse> Visits);
