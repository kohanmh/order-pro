using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.SearchProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class SearchProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/products/search", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var query = new SearchProductsQuery(
                request.Q ?? "",
                request.All,
                request.Limit ?? 20,
                request.Cursor,
                userId);
            Result<SearchProductsResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("SearchProducts")
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<SearchProductsResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Products);
    }
    internal sealed record Request(
     string? Q = null,
     bool All = false,
     int? Limit = null,
     string? Cursor = null);
}
