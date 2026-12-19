namespace OrderPro.Modules.Customers.Presentation.Stores;

internal static class StoreEndpoints
{
    public static RouteGroupBuilder MapStoreApi(this IEndpointRouteBuilder app)
    {
        return app.MapGroup("stores")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Stores);
    }
}
