namespace OrderPro.Modules.Identity.Presentation;

internal static class IdentityAdminEndpoints
{
    public static RouteGroupBuilder MapIdentityAdminApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("identity/admin")
            .RequireAuthorization(PermissionCode.GetUser)
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Identity);
    }
}
