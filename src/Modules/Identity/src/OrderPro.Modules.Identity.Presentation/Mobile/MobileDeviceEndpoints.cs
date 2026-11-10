using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Devices.Commands.ApproveUserDevice;
using OrderPro.Modules.Identity.Application.Devices.Commands.RevokeUserDevice;
using OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Mobile;

internal sealed class MobileDeviceEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/devices/", async (
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MobileDeviceListResponse> result = await sender.Send(
                new ListMobileDevicesQuery(claims.GetUserId(), CurrentDeviceId(httpContext)),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.CustomerDevicesWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);

        app.MapPost("mobile/devices/{id:guid}/approve", async (
            Guid id,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ApproveUserDeviceCommand(claims.GetUserId(), id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.CustomerDevicesWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);

        app.MapDelete("mobile/devices/{id:guid}", async (
            Guid id,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new RevokeUserDeviceCommand(claims.GetUserId(), id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.CustomerDevicesWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }

    private static string? CurrentDeviceId(HttpContext httpContext)
    {
        string header = httpContext.Request.Headers["X-OrderPro-Device"].ToString();
        return string.IsNullOrWhiteSpace(header) ? null : header.Trim();
    }
}
