using OrderPro.Modules.Ordering.Domain.Orders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderStats;

internal sealed class GetIntelOrderStatsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock)
    : IQueryHandler<GetIntelOrderStatsQuery, IReadOnlyList<IntelOrderStatResponse>>
{
    public async Task<Result<IReadOnlyList<IntelOrderStatResponse>>> Handle(
        GetIntelOrderStatsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int days = request.Days < 1 ? 365 : Math.Min(request.Days, 3650);
        DateTime since = clock.UtcNow.AddDays(-days);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                o.CustomerId,
                o.UserId,
                COUNT(*) AS Frequency,
                SUM(o.TotalMinorUnits) AS MonetaryMinorUnits,
                MAX(o.CreatedAtUtc) AS LastOrderAtUtc
            FROM [ordering].Orders AS o
            WHERE o.CreatedAtUtc >= @Since
              AND o.Status NOT IN @ExcludedStatuses
              AND o.CustomerId IS NOT NULL
            GROUP BY o.CustomerId, o.UserId;
            """;

        int[] excludedStatuses = [(int)OrderStatus.Cancelled, (int)OrderStatus.Rejected];
        List<IntelOrderStatResponse> rows =
            (await connection.QueryAsync<IntelOrderStatResponse>(new CommandDefinition(
                sql,
                new { Since = since, ExcludedStatuses = excludedStatuses }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
