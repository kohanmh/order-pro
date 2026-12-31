using OrderPro.Modules.Ordering.Application.Deliveries.Queries.Persistence;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;

namespace OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;

internal sealed class GetDriverDeliveriesQueryHandler(IDeliveriesQueryRepository repository)
    : IQueryHandler<GetDriverDeliveriesQuery, IReadOnlyList<DeliveryAssignmentResponse>>
{
    public async Task<Result<IReadOnlyList<DeliveryAssignmentResponse>>> Handle(
        GetDriverDeliveriesQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        (IReadOnlyList<DeliveryAssignmentResponse> rows, IReadOnlyList<GiftRow> gifts) batch = await repository.GetDriverDeliveriesAsync(request.DriverId, cancellationToken);
        IReadOnlyList<DeliveryAssignmentResponse> rows = batch.rows;
        ILookup<Guid, GiftRow> gifts = batch.gifts.ToLookup(row => row.OrderId);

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

    internal sealed record GiftRow(
        Guid OrderId, Guid OrderLineId, Guid ProductId, string Name, int Quantity, string Unit, string GiftReference);
}
