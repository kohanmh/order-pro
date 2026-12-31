using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Schedules;

using OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Queries.GetSchedule;
using OrderPro.Modules.FieldSales.Application.ScheduleExceptions;
using OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Queries;
using OrderPro.Modules.FieldSales.Application.Schedules.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Schedules.Queries;

internal sealed partial class ScheduleQueryRepository
{
    public async Task<List<ScheduleExceptionResponse>> GetScheduleExceptionsAsync(GetScheduleExceptionsQuery request, CancellationToken cancellationToken)
    {
        const string sql =
        """
            SELECT TOP (250) e.Id, e.Date, e.RouteId, e.VisitorId, e.Action, e.ReplacementVisitorId,
                   e.Reason, e.CreatedAtUtc
            FROM [fieldsales].ScheduleExceptions AS e
            WHERE (@Day IS NULL OR e.Date = @Day)
            ORDER BY e.Date DESC, e.Id;
        """;
        var day = request.Day?.ToDateTime(TimeOnly.MinValue);
        var rows = (await executor.QueryAsync<ScheduleExceptionResponse>(QueryConsistency.Eventual, "fieldsales.GetScheduleExceptions.QueryAsync", sql, new { day }, cancellationToken)).ToList();
        return rows;
    }
}
