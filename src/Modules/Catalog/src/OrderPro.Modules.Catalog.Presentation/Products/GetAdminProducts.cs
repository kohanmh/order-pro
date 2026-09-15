using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetAdminProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/products", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminProductsQuery(Page: page, PageSize: pageSize, searchTerm ?? string.Empty);

            Result<PaginatedResult<ProductAdminResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<PaginatedResult<ProductAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
