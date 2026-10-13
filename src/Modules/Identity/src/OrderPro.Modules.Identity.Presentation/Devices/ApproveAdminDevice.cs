using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Devices.Commands.ApproveAdminDevice;

namespace OrderPro.Modules.Identity.Presentation.Devices;

internal sealed class ApproveAdminDevice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapPost("devices/{id:guid}/approve", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ApproveAdminDeviceCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.ModifyUser);
    }
}
