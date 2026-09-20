namespace OrderPro.Modules.Identity.Presentation.Roles;

internal static class RoleEndpoints
{
    public static RouteGroupBuilder MapRoleApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("roles")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Roles);
    }
}