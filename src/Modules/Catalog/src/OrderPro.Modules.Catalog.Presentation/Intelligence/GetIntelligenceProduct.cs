using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProduct;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetIntelligenceProducts;

namespace OrderPro.Modules.Catalog.Presentation.Intelligence;

internal sealed class GetIntelligenceProduct : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/intelligence/products/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IntelligenceProductResponse> result =
                await sender.Send(new GetIntelligenceProductQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IntelligenceProductResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Intelligence);
    }
}
