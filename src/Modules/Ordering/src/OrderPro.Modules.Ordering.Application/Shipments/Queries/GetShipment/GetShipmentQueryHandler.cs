using OrderPro.Modules.Ordering.Application.Shipments.Queries.Persistence;
using OrderPro.Modules.Ordering.Domain.Shipments;

namespace OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipment;

internal sealed class GetShipmentQueryHandler(IShipmentsQueryRepository repository)
    : IQueryHandler<GetShipmentQuery, ShipmentResponse>
{
    public async Task<Result<ShipmentResponse>> Handle(
        GetShipmentQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ShipmentRow? row = await repository.GetShipmentAsync(request.ShipmentId, cancellationToken);
        if (row is null)
        {
            return Result.Failure<ShipmentResponse>(ShipmentErrors.NotFound(request.ShipmentId));
        }

        IReadOnlyList<ShipmentResponse> composed = await ShipmentReadComposer.LoadAsync(repository, [row], cancellationToken);
        return composed[0];
    }
}
