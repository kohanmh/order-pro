using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Homepage.Commands.UpdateHomepageSection;

namespace OrderPro.Modules.Catalog.Presentation.Homepage;

internal sealed class UpdateHomepageSection : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("catalog/admin/homepage-sections/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateHomepageSectionCommand(
                Id: id,
                Title: request.Title,
                DisplayType: request.DisplayType,
                MaxProducts: request.MaxProducts,
                IdempotencyKey: request.IdempotencyKey,
                RowVersion: request.RowVersion,
                CategoryId: request.CategoryId,
                SortOrder: request.SortOrder,
                IsActive: request.IsActive,
                StartsAtUtc: request.StartsAtUtc,
                EndsAtUtc: request.EndsAtUtc,
                ProductIds: request.ProductIds,
                CustomerIds: request.CustomerIds,
                CustomerCategoryIds: request.CustomerCategoryIds,
                StoreCategoryIds: request.StoreCategoryIds);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Homepage);
    }

    internal sealed class Request
    {
        public string Title { get; init; } = string.Empty;
        public string DisplayType { get; init; } = string.Empty;
        public int MaxProducts { get; init; } = 1;
        public Guid? CategoryId { get; init; }
        public int SortOrder { get; init; }
        public bool IsActive { get; init; } = true;
        public DateTime? StartsAtUtc { get; init; }
        public DateTime? EndsAtUtc { get; init; }
        public IReadOnlyList<Guid>? ProductIds { get; init; }
        public IReadOnlyList<Guid>? CustomerIds { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
    }
}
