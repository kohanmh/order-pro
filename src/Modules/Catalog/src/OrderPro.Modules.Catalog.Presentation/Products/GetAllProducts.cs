using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAllProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetAllProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/products/all", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ProductLookupResponse>> result =
                await sender.Send(new GetAllProductsQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetAllProducts")
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .Produces<Result<IReadOnlyList<ProductLookupResponse>>>(StatusCodes.Status200OK, "application/json")
        .WithTags(Tags.Products);
    }
}
