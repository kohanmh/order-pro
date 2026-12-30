using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseReservation;
using OrderPro.Modules.Inventory.Application.Stocks;

namespace OrderPro.Modules.Inventory.Presentation.Reservations;

internal sealed class ReleaseReservation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/reservations/{id:guid}/release", async (
            Guid id,
            TransitionRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new ReleaseReservationCommand(id, request.IdempotencyKey, request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}
