using OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipmentItem;

namespace OrderPro.Modules.Ordering.Presentation.Shipments;

internal sealed class GetShipmentItem : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/shipment-items/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ShipmentItemLookupResponse> result =
                await sender.Send(new GetShipmentItemQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<ShipmentItemLookupResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Shipments);
    }
}
