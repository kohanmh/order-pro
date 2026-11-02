using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedules;

public sealed record GetRouteSchedulesQuery(
    DateOnly? WeekStart,
    DateOnly? WeekEnd) : IQuery<IReadOnlyList<RouteScheduleListItemResponse>>;
