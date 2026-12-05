using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.ReturnRequests;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Admin;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturns;

internal sealed class GetAdminReturnsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminReturnsQuery, IReadOnlyList<AdminReturnListItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminReturnListItemResponse>>> Handle(
        GetAdminReturnsQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int limit = OrderingLimit.Clamp(request.Limit);
        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status.Trim();

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT TOP (@Limit)
                r.Id,
                r.OrderId,
                r.CustomerId,
                r.Status,
                r.CreatedAtUtc,
                (SELECT COUNT(1) FROM [ordering].ReturnLines AS l WHERE l.ReturnId = r.Id) AS LineCount
            FROM [ordering].ReturnRequests AS r
            WHERE (@OrderId IS NULL OR r.OrderId = @OrderId)
              AND (@Status IS NULL OR r.Status = @Status)
            ORDER BY r.CreatedAtUtc DESC, r.Id DESC;
            """;

        List<AdminReturnListItemResponse> rows = (await connection.QueryAsync<AdminReturnListItemResponse>(new CommandDefinition(
            sql,
            new { Limit = limit, request.OrderId, Status = status }, cancellationToken: cancellationToken))).AsList();
        return rows
            .Select(row => row with { Status = OrderingStatusDisplay.ReturnRequest(row.Status) })
            .ToArray();
    }
}
