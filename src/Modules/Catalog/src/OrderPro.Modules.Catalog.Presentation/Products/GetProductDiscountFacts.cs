using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductDiscountFacts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetProductDiscountFacts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/products/{id:guid}/discount-facts", async (
            Guid id,
            Guid? customerId,
            Guid? storeId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetProductDiscountFactsQuery(
                ProductId: id,
                CustomerId: customerId ?? Guid.Empty,
                StoreId: storeId ?? Guid.Empty);

            Result<ProductDiscountFactsResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<ProductDiscountFactsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
