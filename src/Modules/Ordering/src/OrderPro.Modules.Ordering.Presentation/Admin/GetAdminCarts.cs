using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminCarts;

namespace OrderPro.Modules.Ordering.Presentation.Admin;

internal sealed class GetAdminCarts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/carts", async (
            int? page,
            int? pageSize,
            Guid? customerId,
            string? occupancy,
            string? searchTerm,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<AdminCartResponse>> result =
                await sender.Send(
                    new GetAdminCartsQuery(
                        page ?? 1,
                        pageSize ?? 25,
                        customerId,
                        Bearer(httpContext),
                        occupancy,
                        searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<PaginatedResult<AdminCartResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Admin);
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
