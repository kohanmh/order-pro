using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin;
using OrderPro.Modules.Ordering.Application.Admin.Queries.RouteStops.GetAdminRouteStops;

namespace OrderPro.Modules.Ordering.Presentation.Admin;

internal sealed class GetAdminRouteStops : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/route-stops", async (
            int? page,
            int? pageSize,
            Guid? routeId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<AdminRouteStopResponse>> result =
                await sender.Send(
                    new GetAdminRouteStopsQuery(page ?? 1, pageSize ?? 25, routeId, searchTerm ?? string.Empty),
                    cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<PaginatedResult<AdminRouteStopResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Admin);
    }
}
