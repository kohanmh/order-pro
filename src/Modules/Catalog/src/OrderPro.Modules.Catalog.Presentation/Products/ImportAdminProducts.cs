using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Commands.ImportAdminProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class ImportAdminProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/products/import", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ImportAdminProductsCommand(request.IdempotencyKey, request.Csv),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ImportProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }

    internal sealed class Request
    {
        public string IdempotencyKey { get; init; } = string.Empty;
        public string Csv { get; init; } = string.Empty;
    }
}
