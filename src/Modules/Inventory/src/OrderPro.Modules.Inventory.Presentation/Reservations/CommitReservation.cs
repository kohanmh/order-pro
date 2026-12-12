using OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitReservation;
using OrderPro.Modules.Inventory.Application.Stocks;

namespace OrderPro.Modules.Inventory.Presentation.Reservations;

internal sealed class CommitReservation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/reservations/{id:guid}/commit", async (
            Guid id,
            TransitionRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<InventoryOperationResponse> result = await sender.Send(
                new CommitReservationCommand(id, request.IdempotencyKey, request.CorrelationId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}
