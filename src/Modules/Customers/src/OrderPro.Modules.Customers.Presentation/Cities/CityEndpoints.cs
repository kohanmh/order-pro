namespace OrderPro.Modules.Customers.Presentation.Cities;

internal static class CityEndpoints
{
    public static RouteGroupBuilder MapCityApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("cities")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Cities);
    }
}