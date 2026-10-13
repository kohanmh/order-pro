using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Devices.Commands.RevokeAdminDevice;

namespace OrderPro.Modules.Identity.Presentation.Devices;

internal sealed class RevokeAdminDevice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapPost("devices/{id:guid}/revoke", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new RevokeAdminDeviceCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.ModifyUser);
    }
}
