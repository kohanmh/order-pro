using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

public sealed record GetRouteSchedulesQuery(
    DateOnly? WeekStart,
    DateOnly? WeekEnd) : IQuery<IReadOnlyList<RouteScheduleResponse>>;
