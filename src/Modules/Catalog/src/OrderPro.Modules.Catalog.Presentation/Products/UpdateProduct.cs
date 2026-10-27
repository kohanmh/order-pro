using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.Products.Commands.UpdateProduct;

namespace OrderPro.Modules.Catalog.Presentation.Products;

internal sealed class UpdateProduct : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("catalog/admin/products/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateProductCommand(
                Id: id,
                Name: request.Name,
                Slug: request.Slug,
                Sku:request.Sku,
                Unit: request.Unit,
                MinOrderQuantity: request.MinOrderQuantity,
                MaxOrderQuantity: request.MaxOrderQuantity,
                PackSize: request.PackSize,
                PiecesPerCarton: request.PiecesPerCarton,
                Price: request.Price,
                ConsumerPrice:request.ConsumerPrice,
                IsActive: request.IsActive,
                IsFeatured: request.IsFeatured,
                SortOrder: request.SortOrder,
                RowVersion: request.RowVersion ?? string.Empty,
                IdempotencyKey: request.IdempotencyKey,
                Barcode: request.Barcode,
                BrandId: request.BrandId ?? request.Brand?.Id,
                TaxRateId: request.TaxRateId ?? request.TaxRate?.Id,
                Description: request.Description,
                OutsourceId: request.OutsourceId,
                CategoryIds: CoalesceIds(request.CategoryIds, request.ProductCategories),
                CustomerCategoryIds: CoalesceIds(request.CustomerCategoryIds, request.CustomerCategories),
                StoreCategoryIds: CoalesceIds(request.StoreCategoryIds, request.StoreCategories),
                Images: request.Images);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateProducts)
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
        public NamedRef? Brand { get; init; }
        public NamedRef? TaxRate { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public IReadOnlyList<NamedRef>? ProductCategories { get; init; }
        public IReadOnlyList<NamedRef>? CustomerCategories { get; init; }
        public IReadOnlyList<NamedRef>? StoreCategories { get; init; }
        public IReadOnlyList<UpdateProductImageItem>? Images { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? RowVersion { get; init; }
    }

    internal sealed class NamedRef
    {
        public Guid Id { get; init; }
    }

    private static IReadOnlyList<Guid>? CoalesceIds(
        IReadOnlyList<Guid>? ids,
        IReadOnlyList<NamedRef>? named)
    {
        if (ids is { Count: > 0 })
        {
            return ids;
        }

        return named is null
            ? ids
            : [.. named.Select(item => item.Id).Where(item => item != Guid.Empty)];
    }
}
