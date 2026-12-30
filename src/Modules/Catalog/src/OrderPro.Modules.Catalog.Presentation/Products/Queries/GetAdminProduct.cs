using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetAdminProduct;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class GetAdminProduct : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/products/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ProductAdminDetailResponse> result =
                await sender.Send(new GetAdminProductQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .Produces<Result<ProductAdminDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }
}
