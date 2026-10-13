using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Commands.CreateDeliverySlot;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class CreateDeliverySlot : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/routing/slots", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<DeliverySlotResponse> result = await sender.Send(
                new CreateDeliverySlotCommand(
                    request.VendorBranchId,
                    request.ServiceDate,
                    request.StartsAt,
                    request.EndsAt,
                    request.CapacityOrders,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageRoutes)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    internal sealed record Request(
        Guid VendorBranchId,
        DateOnly ServiceDate,
        TimeOnly StartsAt,
        TimeOnly EndsAt,
        int CapacityOrders,
        string IdempotencyKey);
}
