using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsWithoutCategory;

namespace OrderPro.Modules.Catalog.Presentation.Maintenance;

internal sealed class GetProductsWithoutCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/maintenance/products-without-category", async (
            bool? apply,
            int? expectedCount,
            string? snapshotToken,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            _ = apply;
            var query = new GetProductsWithoutCategoryQuery(expectedCount, snapshotToken);

            Result<ProductCategoryAuditResponse> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<ProductCategoryAuditResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Maintenance);
    }
}
