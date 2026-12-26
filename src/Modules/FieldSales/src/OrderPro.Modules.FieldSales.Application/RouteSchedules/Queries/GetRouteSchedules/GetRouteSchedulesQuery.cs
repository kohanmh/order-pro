namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

public sealed record GetRouteSchedulesQuery(
    DateOnly? WeekStart,
    DateOnly? WeekEnd,
    string SearchTerm = "") : IQuery<IReadOnlyList<RouteScheduleListItemResponse>>;
