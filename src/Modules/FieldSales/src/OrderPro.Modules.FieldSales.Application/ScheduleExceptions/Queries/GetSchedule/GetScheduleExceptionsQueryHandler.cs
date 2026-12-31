using OrderPro.Modules.FieldSales.Application.Schedules.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Queries.GetSchedule;

internal sealed class GetScheduleExceptionsQueryHandler(IScheduleQueryRepository queries)
    : IQueryHandler<GetScheduleExceptionsQuery, IReadOnlyList<ScheduleExceptionResponse>>
{
    public async Task<Result<IReadOnlyList<ScheduleExceptionResponse>>> Handle(
        GetScheduleExceptionsQuery request,
        CancellationToken cancellationToken)
    {
        List<ScheduleExceptionResponse> rows = await queries.GetScheduleExceptionsAsync(request, cancellationToken);

        return rows;
    }
}
