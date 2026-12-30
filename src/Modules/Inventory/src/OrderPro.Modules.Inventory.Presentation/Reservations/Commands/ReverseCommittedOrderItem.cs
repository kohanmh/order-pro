using OrderPro.Modules.Inventory.Application.Reservations.Commands.ReverseCommittedOrderItem;

namespace OrderPro.Modules.Inventory.Presentation.Reservations;

internal sealed class ReverseCommittedOrderItem : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/order-items/{id:guid}/reverse-commit", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ReverseCommittedOrderItemCommand(id), cancellationToken);
            return result.Match(() => Results.Ok(new { Id = id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reservations);
    }
}
