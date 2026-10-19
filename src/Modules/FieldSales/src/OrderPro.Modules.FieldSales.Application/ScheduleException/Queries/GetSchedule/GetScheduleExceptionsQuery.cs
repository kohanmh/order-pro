using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.ScheduleException.Queries.GetSchedule;

public sealed record GetScheduleExceptionsQuery(DateOnly? Day) : IQuery<IReadOnlyList<ScheduleExceptionResponse>>;
