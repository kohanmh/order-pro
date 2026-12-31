using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Settings.Set;

namespace OrderPro.Modules.Identity.Presentation.Settings;

internal sealed class UpdateRuntimeSetting : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("identity/admin/runtime-settings/{key}", async (
            string key,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new UpsertRuntimeSettingCommand(key, request.Value, claims.GetUserId()),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.RuntimeSettingsManage)
        .Produces(StatusCodes.Status200OK)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);
    }

    internal sealed record Request(string? Value);
}
