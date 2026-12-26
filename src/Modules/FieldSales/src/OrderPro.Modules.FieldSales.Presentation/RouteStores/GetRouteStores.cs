using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.FieldSales.Application.RouteStores.Queries.GetRouteStores;

namespace OrderPro.Modules.FieldSales.Presentation.RouteStores;

internal sealed class GetRouteStores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("fieldsales/admin/route-stores", async (
            Guid? routeId,
            string? searchTerm,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<RouteStoreListItemResponse>> result = await sender.Send(
                new GetRouteStoresQuery(routeId, CurrentUser.AccessToken(httpContext), searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadFieldSales)
        .Produces<Result<IReadOnlyList<RouteStoreListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.RouteStores);
    }
}
