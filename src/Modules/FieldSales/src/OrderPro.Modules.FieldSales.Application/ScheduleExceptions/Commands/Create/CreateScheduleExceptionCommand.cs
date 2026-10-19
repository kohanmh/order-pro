using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Commands.Create;

public sealed record CreateScheduleExceptionCommand(
    DateOnly Date,
    Guid? RouteId,
    Guid? VisitorId,
    string Action,
    Guid? ReplacementVisitorId,
    string Reason) : ICommand<ScheduleExceptionResponse>;
