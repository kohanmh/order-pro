namespace OrderPro.Modules.Customers.Presentation.Countries;

internal static class CountryEndpoints
{
    public static RouteGroupBuilder MapCountryApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("countries")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Countries);
    }
}