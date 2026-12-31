using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.AppClients;
using OrderPro.Modules.Identity.Application.Devices.Queries.ListUserDevices;
using OrderPro.Modules.Identity.Presentation.Auth;

namespace OrderPro.Modules.Identity.Presentation.Devices;

internal sealed class ListUserDevices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("auth/devices", async (
            string? searchTerm,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!AuthClients.TryRead(httpRequest, out string clientId))
            {
                return AuthClients.InvalidClient();
            }

            Result<UserDeviceList> result = await sender.Send(
                new ListUserDevicesQuery(claims.GetUserId(), AppClientMapping.FromAuthClientId(clientId), searchTerm ?? ""),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Auth);
    }
}
