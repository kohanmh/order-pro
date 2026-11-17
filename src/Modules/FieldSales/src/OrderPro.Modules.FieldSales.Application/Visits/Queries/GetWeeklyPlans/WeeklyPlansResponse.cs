namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetWeeklyPlans;

public sealed record WeeklyPlansResponse(
    DateOnly WeekStart,
    DateOnly WeekEnd,
    int WeekOffset,
    int Total,
    int Done,
    int Remaining,
    int Ordered,
    int Unverified,
    IReadOnlyList<WeeklyPlanVisitResponse> Visits);
