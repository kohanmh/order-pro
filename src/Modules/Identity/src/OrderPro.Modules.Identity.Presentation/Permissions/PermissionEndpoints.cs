namespace OrderPro.Modules.Identity.Presentation.Permissions;

internal static class PermissionEndpoints
{
    public static RouteGroupBuilder MapPermissionApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("permissions")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Permissions);
    }
}
