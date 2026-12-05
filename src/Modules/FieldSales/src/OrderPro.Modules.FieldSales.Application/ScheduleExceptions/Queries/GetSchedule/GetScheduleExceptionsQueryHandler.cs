using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.FieldSales.Application.Schedules;

namespace OrderPro.Modules.FieldSales.Application.ScheduleExceptions.Queries.GetSchedule;

internal sealed class GetScheduleExceptionsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetScheduleExceptionsQuery, IReadOnlyList<ScheduleExceptionResponse>>
{
    public async Task<Result<IReadOnlyList<ScheduleExceptionResponse>>> Handle(
        GetScheduleExceptionsQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
        """
            SELECT TOP (250) e.Id, e.Date, e.RouteId, e.VisitorId, e.Action, e.ReplacementVisitorId,
                   e.Reason, e.CreatedAtUtc
            FROM [fieldsales].ScheduleExceptions AS e
            WHERE (@Day IS NULL OR e.Date = @Day)
            ORDER BY e.Date DESC, e.Id;
        """;
        var day = request.Day?.ToDateTime(TimeOnly.MinValue);
        List<ScheduleExceptionResponse> rows = (await connection.QueryAsync<ScheduleExceptionResponse>(new CommandDefinition(sql, new { day }, cancellationToken: cancellationToken))).AsList();

        return rows;
    }
}
