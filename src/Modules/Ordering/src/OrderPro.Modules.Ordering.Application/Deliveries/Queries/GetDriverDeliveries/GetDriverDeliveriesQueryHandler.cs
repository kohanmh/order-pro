using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;

internal sealed class GetDriverDeliveriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetDriverDeliveriesQuery, IReadOnlyList<DeliveryAssignmentResponse>>
{
    public async Task<Result<IReadOnlyList<DeliveryAssignmentResponse>>> Handle(
        GetDriverDeliveriesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            $"""
            SELECT
                a.[Id] AS {nameof(DeliveryAssignmentResponse.Id)},
                a.[OrderId] AS {nameof(DeliveryAssignmentResponse.OrderId)},
                a.[Status] AS {nameof(DeliveryAssignmentResponse.Status)},
                a.[ProofObjectKey] AS {nameof(DeliveryAssignmentResponse.ProofObjectKey)},
                a.[FailureReason] AS {nameof(DeliveryAssignmentResponse.FailureReason)}
            FROM [ordering].DeliveryAssignments AS a
            WHERE a.[DriverId] = @DriverId
            ORDER BY a.[AssignedAtUtc] DESC;

            SELECT l.OrderId, l.Id AS OrderLineId, l.ProductId, l.ProductNameSnapshot AS Name,
                l.Quantity, l.UnitSnapshot AS Unit, l.PricingReference AS GiftReference
            FROM [ordering].OrderLines AS l
            WHERE l.PricingSource = N'volume_gift'
              AND EXISTS (SELECT 1 FROM [ordering].DeliveryAssignments AS a
                  WHERE a.OrderId = l.OrderId AND a.DriverId = @DriverId)
            ORDER BY l.Id;
            """;

        await using SqlMapper.GridReader grid = await connection.QueryMultipleAsync(
            new CommandDefinition(sql, new { request.DriverId }, cancellationToken: cancellationToken));
        List<DeliveryAssignmentResponse> rows = (await grid.ReadAsync<DeliveryAssignmentResponse>()).AsList();
        ILookup<Guid, GiftRow> gifts = (await grid.ReadAsync<GiftRow>()).ToLookup(row => row.OrderId);

        DeliveryAssignmentResponse[] items =
        [
            .. rows.Select(row => row with
            {
                Status = OrderingStatusDisplay.Delivery(row.Status),
                GiftItems = [.. gifts[row.OrderId].Select(item => new DeliveryGiftItemResponse(
                    item.OrderLineId, item.ProductId, item.Name, item.Quantity, OrderUnitDisplay.ToFa(item.Unit),
                    item.GiftReference))]
            })
        ];
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, request.SearchTerm);
        if (term.Length == 0)
        {
            return items;
        }

        return items.Where(item =>
                item.Id.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.OrderId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Status.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (item.FailureReason?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                || item.GiftItems.Any(gift =>
                    gift.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || gift.ProductId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
    }

    private sealed record GiftRow(
        Guid OrderId, Guid OrderLineId, Guid ProductId, string Name, int Quantity, string Unit, string GiftReference);
}
