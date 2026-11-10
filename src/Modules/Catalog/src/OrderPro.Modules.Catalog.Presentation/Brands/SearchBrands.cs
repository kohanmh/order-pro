using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Brands.Queries.SearchBrands;

namespace OrderPro.Modules.Catalog.Presentation.Brands;

internal sealed class SearchBrands : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/brands/search", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var query = new SearchBrandsQuery(
                request.Q ?? "",
                request.All,
                request.Limit ?? 20,
                request.Cursor,
                userId);
            Result<SearchBrandsResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<SearchBrandsResponse>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Brands);
    }

    internal sealed record Request(
        string? Q = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null);
}
