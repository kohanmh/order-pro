using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.Products.Queries.LookupProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class LookupProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/products/lookup", async (
            Request request,
            ISender sender) =>
        {
            var query = new LookupProductsQuery(request.Ids);
            Result<IReadOnlyList<ProductLookupResponse>> result = await sender.Send(query);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Catalog);
    }

    internal sealed class Request
    {
        public List<Guid> Ids { get; init; } = [];
    }
}