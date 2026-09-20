namespace OrderPro.Modules.Customers.Presentation.Provinces;

internal static class ProvinceEndpoints
{
    public static RouteGroupBuilder MapProvinceApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("provinces")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Provinces);
    }
}