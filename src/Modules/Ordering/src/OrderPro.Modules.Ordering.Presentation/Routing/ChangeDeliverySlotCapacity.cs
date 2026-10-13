using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.ChangeDeliverySlotCapacity;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class ChangeDeliverySlotCapacity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("ordering/admin/routing/slots/{id:guid}/capacity", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DeliverySlotResponse> result = await sender.Send(
                new ChangeDeliverySlotCapacityCommand(
                    id,
                    request.CapacityOrders,
                    request.RowVersion,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageRoutes)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    internal sealed record Request(int CapacityOrders, string RowVersion, string IdempotencyKey);
}
