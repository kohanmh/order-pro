using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Queries.GetSchedule;

public sealed record GetScheduleExceptionsQuery(DateOnly? Day) : IQuery<IReadOnlyList<ScheduleExceptionResponse>>;
