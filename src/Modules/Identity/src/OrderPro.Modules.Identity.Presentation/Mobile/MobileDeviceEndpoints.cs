using OrderPro.Modules.Identity.Domain;
using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.AppClients;
using OrderPro.Modules.Identity.Application.Devices.Commands.ApproveUserDevice;
using OrderPro.Modules.Identity.Application.Devices.Commands.RegisterDevice;
using OrderPro.Modules.Identity.Application.Devices.Commands.RevokeUserDevice;
using OrderPro.Modules.Identity.Application.Devices.Commands.ValidateDevice;
using OrderPro.Modules.Identity.Application.Devices.Queries.ListMobileDevices;
using OrderPro.Modules.Identity.Presentation.Auth;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Mobile;

internal sealed class MobileDeviceEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/devices/", async (
            string? searchTerm,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!AuthClients.TryRead(httpContext.Request, out string clientId))
            {
                return AuthClients.InvalidClient();
            }

            AppClient appClient = AppClientMapping.FromAuthClientId(clientId);
            Result<MobileDeviceListResponse> result = await sender.Send(
                new ListMobileDevicesQuery(
                    claims.GetUserId(),
                    appClient,
                    CurrentInstallationId(httpContext),
                    searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.CustomerDevicesWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);

        app.MapPost("mobile/devices/register", async (
            RegisterMobileDeviceRequest body,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!AuthClients.TryRead(httpRequest, out string clientId))
            {
                return AuthClients.InvalidClient();
            }

            Result<RegisterDeviceResponse> result = await sender.Send(
                new RegisterDeviceCommand(
                    claims.GetUserId(),
                    AppClientMapping.FromAuthClientId(clientId),
                    body.Platform,
                    body.InstallationId,
                    body.DeviceName,
                    body.DeviceModel,
                    body.OsVersion,
                    body.AppVersion,
                    body.PushToken,
                    body.PushProvider ?? PushProvider.Fcm,
                    claims.GetExternalSessionId()),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.CustomerDevicesWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth)
        .Produces<Result<RegisterDeviceResponse>>(StatusCodes.Status200OK, "application/json");

        app.MapPost("mobile/devices/validate", async (
            ValidateMobileDeviceRequest body,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!AuthClients.TryRead(httpRequest, out string clientId))
            {
                return AuthClients.InvalidClient();
            }

            Result<RegisterDeviceResponse> result = await sender.Send(
                new ValidateDeviceCommand(
                    claims.GetUserId(),
                    AppClientMapping.FromAuthClientId(clientId),
                    body.InstallationId,
                    body.DeviceName,
                    body.DeviceModel,
                    body.OsVersion,
                    body.AppVersion,
                    claims.GetExternalSessionId()),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.CustomerDevicesWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth)
        .Produces<Result<RegisterDeviceResponse>>(StatusCodes.Status200OK, "application/json");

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

    private static Guid? CurrentInstallationId(HttpContext httpContext)
    {
        string header = httpContext.Request.Headers["X-OrderPro-Installation"].ToString();
        return Guid.TryParse(header, out Guid id) && id != Guid.Empty ? id : null;
    }

    private sealed record RegisterMobileDeviceRequest(
        string Platform,
        Guid? InstallationId = null,
        string? DeviceName = null,
        string? DeviceModel = null,
        string? OsVersion = null,
        string? AppVersion = null,
        string? PushToken = null,
        PushProvider? PushProvider = null);

    private sealed record ValidateMobileDeviceRequest(
        Guid InstallationId,
        string? DeviceName = null,
        string? DeviceModel = null,
        string? OsVersion = null,
        string? AppVersion = null);
}
