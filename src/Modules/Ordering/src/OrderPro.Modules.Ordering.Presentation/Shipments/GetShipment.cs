using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipment;

namespace OrderPro.Modules.Ordering.Presentation.Shipments;

internal sealed class GetShipment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/shipments/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ShipmentResponse> result = await sender.Send(new GetShipmentQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<ShipmentResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Shipments);
    }
}
