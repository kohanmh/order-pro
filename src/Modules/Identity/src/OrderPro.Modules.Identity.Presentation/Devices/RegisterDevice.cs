using OrderPro.Modules.Identity.Domain.Devices.DevicePushTokens;
using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.AppClients;
using OrderPro.Modules.Identity.Application.Devices.Commands.RegisterDevice;
using OrderPro.Modules.Identity.Presentation.Auth;

namespace OrderPro.Modules.Identity.Presentation.Devices;

internal sealed class RegisterDevice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("auth/devices/register", async (
            RegisterDeviceRequest body,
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
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth)
        .Produces<Result<RegisterDeviceResponse>>(StatusCodes.Status200OK, "application/json");
    }

    private sealed record RegisterDeviceRequest(
        string Platform,
        Guid? InstallationId = null,
        string? DeviceName = null,
        string? DeviceModel = null,
        string? OsVersion = null,
        string? AppVersion = null,
        string? PushToken = null,
        PushProvider? PushProvider = null);
}
