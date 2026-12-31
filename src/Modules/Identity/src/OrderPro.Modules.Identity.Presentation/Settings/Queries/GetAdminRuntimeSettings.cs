using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Settings.Get;

namespace OrderPro.Modules.Identity.Presentation.Settings;

internal sealed class GetAdminRuntimeSettings : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("identity/admin/runtime-settings", async (
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<RuntimeSettingItemResponse>> result =
                await sender.Send(new ListAdminRuntimeSettingsQuery(searchTerm ?? string.Empty), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.RuntimeSettingsRead)
        .Produces<Result<IReadOnlyList<RuntimeSettingItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);
    }
}
