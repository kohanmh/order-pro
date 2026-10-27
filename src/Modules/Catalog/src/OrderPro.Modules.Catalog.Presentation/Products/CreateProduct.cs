using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Commands.CreateProduct;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class CreateProduct : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/products", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateProductCommand(
                Name: request.Name,
                Slug: request.Slug,
                Sku: request.Sku,
                Unit: request.Unit,
                MinOrderQuantity: request.MinOrderQuantity,
                MaxOrderQuantity: request.MaxOrderQuantity,
                PackSize: request.PackSize,
                PiecesPerCarton: request.PiecesPerCarton,
                Price: request.Price,
                request.ConsumerPrice,
                IdempotencyKey: request.IdempotencyKey,
                Barcode: request.Barcode,
                BrandId: request.BrandId,
                TaxRateId: request.TaxRateId,
                Description: request.Description,
                IsActive: request.IsActive,
                IsFeatured: request.IsFeatured,
                SortOrder: request.SortOrder,
                OutsourceId: request.OutsourceId,
                CategoryIds: request.CategoryIds,
                CustomerCategoryIds: request.CustomerCategoryIds,
                StoreCategoryIds: request.StoreCategoryIds,
                Images: request.Images);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/catalog/admin/products/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreateProducts)
        .Produces(StatusCodes.Status403Forbidden)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Slug { get; init; } = string.Empty;
        public string Sku { get; init; } = string.Empty;
        public string Unit { get; init; } = string.Empty;
        public string? Barcode { get; init; }
        public Guid? BrandId { get; init; }
        public Guid? TaxRateId { get; init; }
        public string? Description { get; init; }
        public int MinOrderQuantity { get; init; }
        public int MaxOrderQuantity { get; init; }
        public int PackSize { get; init; }
        public int PiecesPerCarton { get; init; }
        public decimal Price { get; init; }
        public decimal ConsumerPrice { get; init; }
        public bool IsActive { get; init; } = true;
        public bool IsFeatured { get; init; }
        public int SortOrder { get; init; }
        public string? OutsourceId { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public IReadOnlyList<CreateProductImageItem>? Images { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
