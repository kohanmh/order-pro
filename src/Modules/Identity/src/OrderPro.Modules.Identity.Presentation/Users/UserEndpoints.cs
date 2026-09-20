namespace OrderPro.Modules.Identity.Presentation.Users;

internal static class UserEndpoints
{
    public static RouteGroupBuilder MapUserApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("users")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Identity);
    }
}