namespace OrderPro.Modules.Customers.Presentation.Geography.Countries;

internal static class CountryEndpoints
{
    public static RouteGroupBuilder MapCountryApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("countries")
            .RequireAuthorization(Permissions.Geography)
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Countries);
    }
}