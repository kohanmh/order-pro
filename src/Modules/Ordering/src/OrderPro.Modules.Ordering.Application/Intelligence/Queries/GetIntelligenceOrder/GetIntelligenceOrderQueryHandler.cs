using OrderPro.Modules.Ordering.Domain.Orders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrder;

internal sealed class GetIntelligenceOrderQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceOrderQuery, IntelligenceOrderResponse>
{
    public async Task<Result<IntelligenceOrderResponse>> Handle(
        GetIntelligenceOrderQuery request,
        CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string sql =
            """
            SELECT
                o.Id,
                o.UserId,
                o.CustomerId,
                o.Status,
                o.SubtotalMinorUnits,
                o.DiscountMinorUnits,
                o.TaxMinorUnits,
                o.TotalMinorUnits,
                o.Currency,
                o.CreatedAtUtc
            FROM [ordering].Orders AS o
            WHERE o.Id = @OrderId;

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

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(new CommandDefinition(sql, new { request.OrderId }, cancellationToken: cancellationToken));
        OrderRow? order = await grid.ReadSingleOrDefaultAsync<OrderRow>();
        if (order is null)
        {
            return Result.Failure<IntelligenceOrderResponse>(OrderErrors.NotFound(request.OrderId));
        }

        List<IntelligenceOrderLineResponse> lines = (await grid.ReadAsync<IntelligenceOrderLineResponse>()).AsList();
        return new IntelligenceOrderResponse(
            order.Id,
            order.UserId,
            order.CustomerId,
            OrderStatusParser.ToWire(order.Status),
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
        Guid UserId,
        Guid CustomerId,
        int Status,
        long SubtotalMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        long TotalMinorUnits,
        string Currency,
        DateTime CreatedAtUtc);
}
