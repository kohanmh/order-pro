using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Domain.Orders;

namespace OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminOrder;

internal sealed class GetAdminOrderQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminOrderQuery, AdminOrderDetailResponse>
{
    public async Task<Result<AdminOrderDetailResponse>> Handle(
        GetAdminOrderQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string orderSql =
            """
            SELECT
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
            WHERE o.Id = @OrderId;
            """;

        OrderRow? order = await connection.QuerySingleOrDefaultAsync<OrderRow>(orderSql, new { request.OrderId });
        if (order is null)
        {
            return Result.Failure<AdminOrderDetailResponse>(OrderErrors.NotFound(request.OrderId));
        }

        const string lineSql =
            """
            SELECT
                l.Id,
                l.ProductId,
                l.VendorProductId,
                l.VendorBranchId,
                l.Quantity,
                l.UnitPriceMinorUnits,
                l.DiscountMinorUnits,
                l.TaxMinorUnits,
                l.Currency
            FROM [ordering].OrderLines AS l
            WHERE l.OrderId = @OrderId
            ORDER BY l.Id;
            """;

        List<AdminOrderLineResponse> lines = (await connection.QueryAsync<AdminOrderLineResponse>(
            lineSql,
            new { request.OrderId })).AsList();

        return new AdminOrderDetailResponse(
            order.Id,
            order.CustomerId,
            order.UserId,
            order.Status,
            order.SubtotalMinorUnits,
            order.DiscountMinorUnits,
            order.TaxMinorUnits,
            order.TotalMinorUnits,
            order.Currency,
            order.CreatedAtUtc,
            lines);
    }

    private sealed record OrderRow(
        Guid Id,
        Guid CustomerId,
        Guid UserId,
        string Status,
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long TotalMinorUnits,
        string Currency,
        DateTime CreatedAtUtc);
}
