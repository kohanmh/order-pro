using OrderPro.Modules.Ordering.Domain.Orders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.IntelOrderCounts;

internal sealed class GetIntelOrderCountsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock)
    : IQueryHandler<GetIntelOrderCountsQuery, IReadOnlyList<IntelOrderCountResponse>>
{
    public async Task<Result<IReadOnlyList<IntelOrderCountResponse>>> Handle(
        GetIntelOrderCountsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid[] ids = request.CustomerIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        if (ids.Length == 0)
        {
            return Array.Empty<IntelOrderCountResponse>();
        }

        int days = request.Days < 1 ? 1 : Math.Min(request.Days, 3650);
        DateTime since = clock.UtcNow.AddDays(-days);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                o.CustomerId,
                COUNT(*) AS Count
            FROM [ordering].Orders AS o
            WHERE o.CreatedAtUtc >= @Since
              AND o.Status NOT IN @ExcludedStatuses
              AND o.CustomerId IN @CustomerIds
            GROUP BY o.CustomerId;
            """;

        int[] excludedStatuses = [(int)OrderStatus.Cancelled, (int)OrderStatus.Rejected];
        List<IntelOrderCountResponse> rows =
            (await connection.QueryAsync<IntelOrderCountResponse>(new CommandDefinition(
                sql,
                new { Since = since, CustomerIds = ids, ExcludedStatuses = excludedStatuses }, cancellationToken: cancellationToken))).AsList();
        return rows;
    }
}
