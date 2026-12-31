using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Devices.Commands.ApproveUserDevice;

namespace OrderPro.Modules.Identity.Presentation.Devices;

internal sealed class ApproveUserDevice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/devices/{id:guid}/approve", async (
            Guid id,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ApproveUserDeviceCommand(claims.GetUserId(), id),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }
}