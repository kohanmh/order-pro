using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetPermittedProductIds;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetPermittedProductIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/products/permitted-ids", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Guid[] productIds = (request.ProductIds ?? [])
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToArray();

            Result<IReadOnlyList<Guid>> result = await sender.Send(
                new GetPermittedProductIdsQuery(productIds, userId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCatalogRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? ProductIds { get; init; }
    }
}
