using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Shipments;
using OrderPro.Modules.Ordering.Application.Shipments.Queries.GetShipments;

namespace OrderPro.Modules.Ordering.Presentation.Shipments;

internal sealed class GetShipments : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/shipments/", async (
            Guid? orderId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ShipmentResponse>> result =
                await sender.Send(new GetShipmentsQuery(orderId, status), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<ShipmentResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Shipments);
    }
}
