using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Devices.Commands.ApproveUserDevice;
using OrderPro.Modules.Identity.Application.Devices.Commands.RevokeUserDevice;
using OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Devices;

internal sealed class DeviceEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("auth/devices", async (ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<UserDeviceList> result = await sender.Send(new ListUserDevicesQuery(claims.GetUserId()), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Auth);

        app.MapPost("auth/devices/{id:guid}/approve", async (Guid id, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ApproveUserDeviceCommand(claims.GetUserId(), id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Auth);

        app.MapPost("auth/devices/{id:guid}/revoke", async (Guid id, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new RevokeUserDeviceCommand(claims.GetUserId(), id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Auth);
    }
}
