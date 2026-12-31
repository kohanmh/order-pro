using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Schedules;

using OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Queries.GetSchedule;
using OrderPro.Modules.FieldSales.Application.ScheduleExceptions;
using OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Queries;

namespace OrderPro.Modules.FieldSales.Application.Schedules.Queries.Persistence;

internal partial interface IScheduleQueryRepository : IQueryRepository
{
    Task<List<ScheduleExceptionResponse>> GetScheduleExceptionsAsync(GetScheduleExceptionsQuery request, CancellationToken cancellationToken);
}
