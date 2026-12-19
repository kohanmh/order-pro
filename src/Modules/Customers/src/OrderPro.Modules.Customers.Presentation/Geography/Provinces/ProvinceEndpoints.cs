namespace OrderPro.Modules.Customers.Presentation.Geography.Provinces;

internal static class ProvinceEndpoints
{
    public static RouteGroupBuilder MapProvinceApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("provinces")
            .RequireAuthorization(Permissions.Geography)
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Provinces);
    }
}