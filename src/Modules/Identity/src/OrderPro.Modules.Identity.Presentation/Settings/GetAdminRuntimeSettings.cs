using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Settings.Get;

namespace OrderPro.Modules.Identity.Presentation.Settings;

internal sealed class GetAdminRuntimeSettings : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("identity/admin/runtime-settings", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<RuntimeSettingItemResponse>> result =
                await sender.Send(new ListAdminRuntimeSettingsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.RuntimeSettingsRead)
        .Produces<Result<IReadOnlyList<RuntimeSettingItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);
    }
}
