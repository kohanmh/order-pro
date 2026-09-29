using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Settings;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Settings;

internal sealed class RuntimeSettingEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("identity/settings", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedRuntimeSetting>> result =
                await sender.Send(new ListRuntimeSettingsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);

        app.MapPut("identity/settings/{key}", async (
            string key,
            UpsertBody body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new UpsertRuntimeSettingCommand(key, body.Value, claims.GetUserId()),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);

        app.MapGet("identity/admin/runtime-settings", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<AdminRuntimeSetting>> result =
                await sender.Send(new ListAdminRuntimeSettingsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);

        app.MapPut("identity/admin/runtime-settings/{key}", async (
            string key,
            UpsertBody body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new UpsertRuntimeSettingCommand(key, body.Value, claims.GetUserId()),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);

        app.MapDelete("identity/admin/runtime-settings/{key}", async (
            string key,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new DeleteRuntimeSettingCommand(key), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Identity);
    }

    internal sealed record UpsertBody(string? Value);
}
