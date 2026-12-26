using OrderPro.Modules.Ordering.Application.Routing;
using OrderPro.Modules.Ordering.Application.Routing.Queries.GetDeliveryRoutes;

namespace OrderPro.Modules.Ordering.Presentation.Routing;

internal sealed class GetDeliveryRoutes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/routing/routes", async (
            DateOnly? serviceDate,
            Guid? driverId,
            string? status,
            string? searchTerm,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<DeliveryRouteResponse>> result = await sender.Send(
                new GetDeliveryRoutesQuery(
                    serviceDate,
                    driverId,
                    status,
                    Bearer(httpContext),
                    searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<IReadOnlyList<DeliveryRouteResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Routing);
    }

    private static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }
}
