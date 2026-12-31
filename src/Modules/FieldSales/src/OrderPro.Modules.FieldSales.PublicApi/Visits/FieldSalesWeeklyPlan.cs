namespace OrderPro.Modules.FieldSales.PublicApi;

public sealed record FieldSalesWeeklyPlan(
    DateOnly WeekStart,
    DateOnly WeekEnd,
    int WeekOffset,
    int Total,
    int Done,
    int Remaining,
    int Ordered,
    int Unverified,
    IReadOnlyList<FieldSalesWeeklyVisit> Visits);
