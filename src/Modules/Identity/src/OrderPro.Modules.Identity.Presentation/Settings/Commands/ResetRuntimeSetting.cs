using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Settings.Reset;

namespace OrderPro.Modules.Identity.Presentation.Settings;

internal sealed class ResetRuntimeSetting : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("identity/admin/runtime-settings/{key}", async (
            string key,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ResetRuntimeSettingCommand(key, claims.GetUserId()),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.RuntimeSettingsManage)
        .Produces(StatusCodes.Status204NoContent)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);
    }
}
