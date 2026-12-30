using OrderPro.Modules.Inventory.Application.Reservations.Commands.CommitOrderItemReservations;

namespace OrderPro.Modules.Inventory.Presentation.Reservations;

internal sealed class CommitOrderItemReservations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/order-items/{id:guid}/commit", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new CommitOrderItemReservationsCommand(id), cancellationToken);
            return result.Match(count => Results.Ok(new { Count = count }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}
