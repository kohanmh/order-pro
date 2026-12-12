using OrderPro.Modules.Inventory.Application.Warehouses.Commands.ArchiveWarehouse;

namespace OrderPro.Modules.Inventory.Presentation.Warehouses;

internal sealed class ArchiveWarehouse : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("inventory/admin/warehouses/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ArchiveWarehouseCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Warehouses);
    }
}
