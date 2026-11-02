using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Queries.GetRouteSchedule;

public sealed record GetRouteScheduleQuery(Guid ScheduleId)
    : IQuery<RouteScheduleDetailResponse>;
