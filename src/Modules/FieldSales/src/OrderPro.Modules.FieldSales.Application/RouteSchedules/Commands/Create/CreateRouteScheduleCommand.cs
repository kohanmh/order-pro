using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.RouteSchedules.Commands.Create;

public sealed record CreateRouteScheduleCommand(
    Guid RouteId,
    Guid VisitorId,
    int Weekday,
    int CycleWeeks,
    int CycleOffset,
    bool IsRecurring,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsActive) : ICommand<RouteScheduleResponse>;
