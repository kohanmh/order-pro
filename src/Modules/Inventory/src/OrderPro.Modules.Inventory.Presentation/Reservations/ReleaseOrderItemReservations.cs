using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderItemReservations;

namespace OrderPro.Modules.Inventory.Presentation.Reservations;

internal sealed class ReleaseOrderItemReservations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/order-items/{id:guid}/release", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new ReleaseOrderItemReservationsCommand(id), cancellationToken);
            return result.Match(count => Results.Ok(new { Count = count }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}
