using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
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
                Unit: request.Unit,
                MinOrderQuantity: request.MinOrderQuantity,
                MaxOrderQuantity: request.MaxOrderQuantity,
                PackSize: request.PackSize,
                PiecesPerCarton: request.PiecesPerCarton,
                Price: request.Price,
                IsActive: request.IsActive,
                IsFeatured: request.IsFeatured,
                SortOrder: request.SortOrder,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                Barcode: request.Barcode,
                BrandId: request.BrandId,
                TaxRateId: request.TaxRateId,
                Description: request.Description,
                OutsourceId: request.OutsourceId,
                CategoryIds: request.CategoryIds,
                CustomerCategoryIds: request.CustomerCategoryIds,
                StoreCategoryIds: request.StoreCategoryIds);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Products);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Slug { get; init; } = string.Empty;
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
        public bool IsActive { get; init; } = true;
        public bool IsFeatured { get; init; }
        public int SortOrder { get; init; }
        public string? OutsourceId { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
    }
}
