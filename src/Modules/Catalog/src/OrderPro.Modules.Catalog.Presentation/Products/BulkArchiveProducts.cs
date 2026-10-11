using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Commands.BulkArchiveProducts;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class BulkArchiveProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/products/bulk-archive", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new BulkArchiveProductsCommand(
                    request.IdempotencyKey,
                    request.Items.Select(item => new BulkArchiveProductItem(item.Id, item.RowVersion)).ToArray()),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DeleteProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }

    internal sealed class Request
    {
        public string IdempotencyKey { get; init; } = string.Empty;
        public IReadOnlyList<Item> Items { get; init; } = [];
    }

    internal sealed class Item
    {
        public Guid Id { get; init; }
        public string RowVersion { get; init; } = string.Empty;
    }
}
