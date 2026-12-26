using OrderPro.Modules.Ordering.Domain.Orders;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

internal sealed class GetIntelligenceOrdersQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetIntelligenceOrdersQuery, IReadOnlyList<IntelligenceOrderResponse>>
{
    public async Task<Result<IReadOnlyList<IntelligenceOrderResponse>>> Handle(
        GetIntelligenceOrdersQuery request,
        CancellationToken cancellationToken)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        string? search = term.Length == 0 ? null : term;
        int[] statusMatches = search is null
            ? []
            : [.. Enum.GetValues<OrderStatus>()
                .Where(status => OrderStatusParser.ToWire(status).Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(status => (int)status)];
        bool hasStatusMatch = statusMatches.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        const string orderSql =
            """
            SELECT TOP (500)
                o.[Id],
                o.[UserId],
                o.[CustomerId],
                o.[Status],
                o.[SubtotalMinorUnits],
                o.[DiscountMinorUnits],
                o.[TaxMinorUnits],
                o.[TotalMinorUnits],
                o.[Currency],
                o.[CreatedAtUtc]
            FROM [ordering].Orders AS o
            WHERE (@CustomerId IS NULL OR o.[CustomerId] = @CustomerId)
              AND (
                    @Search IS NULL
                    OR CONVERT(nvarchar(36), o.[Id]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[UserId]) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), o.[CustomerId]) LIKE N'%' + @Search + N'%'
                    OR LOWER(o.[Currency]) LIKE N'%' + LOWER(@Search) + N'%'
                    OR (@HasStatusMatch = 1 AND o.[Status] IN @StatusMatches)
                    OR EXISTS (
                        SELECT 1
                        FROM [ordering].OrderLines AS l
                        WHERE l.[OrderId] = o.[Id]
                          AND (
                                CONVERT(nvarchar(36), l.[Id]) LIKE N'%' + @Search + N'%'
                                OR CONVERT(nvarchar(36), l.[ProductId]) LIKE N'%' + @Search + N'%'
                              )
                    )
                  )
            ORDER BY o.[CreatedAtUtc] DESC;
            """;

        List<OrderRow> orders = (await connection.QueryAsync<OrderRow>(
            new CommandDefinition(
                orderSql,
                new
                {
                    request.CustomerId,
                    Search = search,
                    HasStatusMatch = hasStatusMatch ? 1 : 0,
                    StatusMatches = hasStatusMatch ? statusMatches : [int.MinValue]
                },
                cancellationToken: cancellationToken))).AsList();
        if (orders.Count == 0)
        {
            return Array.Empty<IntelligenceOrderResponse>();
        }

        Guid[] orderIds = orders.Select(x => x.Id).ToArray();
        const string lineSql =
            """
            SELECT
                l.[Id],
                l.[OrderId],
                l.[ProductId],
                l.[VendorProductId],
                l.[VendorBranchId],
                l.[Quantity],
                l.[UnitPriceMinorUnits],
                l.[DiscountMinorUnits],
                l.[TaxMinorUnits],
                l.[Currency]
            FROM [ordering].OrderLines AS l
            WHERE l.[OrderId] IN @OrderIds
            ORDER BY l.[Id];
            """;

        List<LineRow> lines = (await connection.QueryAsync<LineRow>(new CommandDefinition(lineSql, new { OrderIds = orderIds }, cancellationToken: cancellationToken))).AsList();
        ILookup<Guid, LineRow> grouped = lines.ToLookup(x => x.OrderId);

        return orders.Select(order => new IntelligenceOrderResponse(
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
            grouped[order.Id].Select(line => new IntelligenceOrderLineResponse(
                line.Id,
                line.ProductId,
                line.VendorProductId,
                line.VendorBranchId,
                line.Quantity,
                line.UnitPriceMinorUnits,
                line.DiscountMinorUnits,
                line.TaxMinorUnits,
                line.Currency)).ToArray())).ToArray();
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

    private sealed record LineRow(
        Guid Id,
        Guid OrderId,
        Guid ProductId,
        Guid VendorProductId,
        Guid? VendorBranchId,
        int Quantity,
        long UnitPriceMinorUnits,
        long DiscountMinorUnits,
        long TaxMinorUnits,
        string Currency);
}
