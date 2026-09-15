using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Categories.Commands.UpdateCategory;

namespace OrderPro.Modules.Catalog.Presentation.Categories;

internal sealed class UpdateCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("catalog/admin/categories/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateCategoryCommand(
                Id: id,
                Name: request.Name,
                Slug: request.Slug,
                ParentId: request.ParentId,
                ImagePath: request.ImagePath,
                SortOrder: request.SortOrder,
                TaxRateId: request.TaxRateId,
                IsActive: request.IsActive,
                PaymentMethodIds: request.PaymentMethodIds,
                DeliveryMethodIds: request.DeliveryMethodIds,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Categories);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Slug { get; init; } = string.Empty;
        public Guid? ParentId { get; init; }
        public string? ImagePath { get; init; }
        public int SortOrder { get; init; }
        public Guid? TaxRateId { get; init; }
        public bool IsActive { get; init; } = true;
        public IReadOnlyList<Guid>? PaymentMethodIds { get; init; }
        public IReadOnlyList<Guid>? DeliveryMethodIds { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
    }
}
