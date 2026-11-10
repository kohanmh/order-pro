using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.GetPromotionDiscovery;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class PreviewProductPrice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/promotions/price-preview", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ProductPricePreviewResponse> result = await sender.Send(
                new PreviewProductPriceQuery(
                    request.ProductId,
                    request.UnitPriceMinorUnits,
                    request.Quantity,
                    request.PiecesPerCarton,
                    request.CategoryIds ?? [],
                    request.CustomerId,
                    request.CustomerCategoryIds ?? [],
                    request.StoreCategoryIds ?? [],
                    request.VendorId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public long UnitPriceMinorUnits { get; init; }
        public int Quantity { get; init; }
        public int PiecesPerCarton { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public Guid? CustomerId { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public Guid? VendorId { get; init; }
    }
}
