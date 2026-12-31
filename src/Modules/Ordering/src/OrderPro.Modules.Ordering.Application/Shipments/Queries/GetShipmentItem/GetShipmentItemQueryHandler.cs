using OrderPro.Modules.Ordering.Application.Shipments.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain;
using OrderPro.Modules.Ordering.Domain.Shipments;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipmentItem;

internal sealed class GetShipmentItemQueryHandler(IShipmentsQueryRepository repository)
    : IQueryHandler<GetShipmentItemQuery, ShipmentItemLookupResponse>
{
    public async Task<Result<ShipmentItemLookupResponse>> Handle(
        GetShipmentItemQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ShipmentItemLookupResponse? row = await repository.GetShipmentItemAsync(request.ShipmentItemId, cancellationToken);

        return row is null
            ? Result.Failure<ShipmentItemLookupResponse>(ShipmentErrors.ItemNotFound(request.ShipmentItemId))
            : row with { ShipmentStatus = OrderingStatusDisplay.Shipment(row.ShipmentStatus) };
    }
}
