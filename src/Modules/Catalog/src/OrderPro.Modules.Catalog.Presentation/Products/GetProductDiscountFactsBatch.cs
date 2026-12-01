using OrderPro.Modules.Catalog.Domain.Products;
using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetProductDiscountFactsBatch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/products/discount-facts", async (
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
                .Take(101)
                .ToArray();
            if (productIds.Length is 0 or > 100)
            {
                return ApiResults.Problem(Result.Failure(ProductErrors.InvalidProductIds));
            }

            Result<IReadOnlyList<ProductDiscountFactsResponse>> result = await sender.Send(
                new GetProductDiscountFactsBatchQuery(
                    productIds,
                    request.CustomerId,
                    request.StoreId,
                    userId),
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
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
    }
}
