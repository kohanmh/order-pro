using OrderPro.Modules.Inventory.Application.Maintenance;
using OrderPro.Modules.Inventory.Application.Maintenance.Commands.QuarantineExpiredLots;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class QuarantineExpiredLots : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/maintenance/quarantine-expired-lots", async (
            bool? apply,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MaintenanceCountResponse> result = await sender.Send(
                new QuarantineExpiredLotsCommand(apply == true, limit),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Maintenance);
    }
}
