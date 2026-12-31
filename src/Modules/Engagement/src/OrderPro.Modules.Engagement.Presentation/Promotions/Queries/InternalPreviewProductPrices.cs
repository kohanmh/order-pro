using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Engagement.Application.Abstractions.Security;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class InternalPreviewProductPrices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/internal/promotions/price-previews", async (
            Request request,
            HttpContext httpContext,
            IOptions<EngagementInternalOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            PreviewProductPriceItem[] items = (request.Items ?? [])
                .Select(item => new PreviewProductPriceItem(
                    item.ProductId,
                    item.UnitPriceMinorUnits,
                    item.Quantity,
                    item.PiecesPerCarton,
                    item.CategoryIds ?? [],
                    item.VendorId,
                    item.ItemId,
                    item.CorrelationId))
                .ToArray();
            Result<IReadOnlyList<ProductPricePreviewItemResponse>> result = await sender.Send(
                new PreviewProductPricesQuery(
                    items,
                    request.CustomerId,
                    request.CustomerCategoryIds ?? [],
                    request.StoreCategoryIds ?? [],
                    request.VendorId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Promotions);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Item>? Items { get; init; }
        public Guid? CustomerId { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public Guid? VendorId { get; init; }
    }

    internal sealed class Item
    {
        public Guid ProductId { get; init; }
        public long UnitPriceMinorUnits { get; init; }
        public int Quantity { get; init; }
        public int PiecesPerCarton { get; init; }
        public IReadOnlyList<Guid>? CategoryIds { get; init; }
        public Guid? VendorId { get; init; }
        public Guid ItemId { get; init; }
        public Guid CorrelationId { get; init; }
    }
}
