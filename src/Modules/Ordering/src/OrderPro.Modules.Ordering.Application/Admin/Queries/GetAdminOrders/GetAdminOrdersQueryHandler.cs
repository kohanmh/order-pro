using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Idempotency;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrders;

internal sealed class GetAdminOrdersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrdersQuery, IReadOnlyList<AdminOrderListItemResponse>>
{
    public async Task<Result<IReadOnlyList<AdminOrderListItemResponse>>> Handle(
        GetAdminOrdersQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        int limit = OrderingLimit.Clamp(request.Limit);
        string? status = null;
        if (!string.IsNullOrWhiteSpace(request.Status)
            && Enum.TryParse(request.Status, true, out OrderStatus parsed))
        {
            status = parsed.ToString();
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string sql =
            """
            SELECT TOP (@Limit)
                o.Id,
                o.CustomerId,
                o.UserId,
                o.Status,
                o.SubtotalMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc
            FROM [ordering].Orders AS o
            WHERE (@CustomerId IS NULL OR o.CustomerId = @CustomerId)
              AND (@Status IS NULL OR o.Status = @Status)
            ORDER BY o.CreatedAtUtc DESC, o.Id DESC;
            """;

        List<AdminOrderListItemResponse> rows = (await connection.QueryAsync<AdminOrderListItemResponse>(
            sql,
            new { Limit = limit, request.CustomerId, Status = status })).AsList();
        return rows;
    }
}
