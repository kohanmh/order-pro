using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Commands.Update;

public sealed record UpdateScheduleExceptionCommand(
    Guid ExceptionId,
    DateOnly Date,
    Guid? RouteId,
    Guid? VisitorId,
    string Action,
    Guid? ReplacementVisitorId,
    string Reason) : ICommand<ScheduleExceptionResponse>;
