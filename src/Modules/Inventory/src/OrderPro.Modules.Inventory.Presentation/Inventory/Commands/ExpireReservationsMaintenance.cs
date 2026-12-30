using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Inventory.Application.Maintenance;
using OrderPro.Modules.Inventory.Application.Maintenance.Commands.ExpireReservationsMaintenance;

namespace OrderPro.Modules.Inventory.Presentation.Inventory;

internal sealed class ExpireReservationsMaintenance : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("inventory/admin/maintenance/expire-reservations", async (
            bool? apply,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MaintenanceCountResponse> result = await sender.Send(
                new ExpireReservationsMaintenanceCommand(apply == true, limit),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageInventory)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Maintenance);
    }
}
