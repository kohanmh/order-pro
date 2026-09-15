using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Categories.Commands.CreateCategory;

namespace OrderPro.Modules.Catalog.Presentation.Categories;

internal sealed class CreateCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/categories", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateCategoryCommand(
                Name: request.Name,
                Slug: request.Slug,
                ParentId: request.ParentId,
                ImagePath: request.ImagePath,
                SortOrder: request.SortOrder,
                TaxRateId: request.TaxRateId,
                IsActive: request.IsActive,
                PaymentMethodIds: request.PaymentMethodIds,
                DeliveryMethodIds: request.DeliveryMethodIds,
                IdempotencyKey: request.IdempotencyKey);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/catalog/admin/categories/{id}", new { id }), ApiResults.Problem);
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
    }
}
