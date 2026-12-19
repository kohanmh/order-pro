namespace OrderPro.Modules.Customers.Presentation.Geography.Cities;

internal static class CityEndpoints
{
    public static RouteGroupBuilder MapCityApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("cities")
            .RequireAuthorization(Permissions.Geography)
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Cities);
    }
}