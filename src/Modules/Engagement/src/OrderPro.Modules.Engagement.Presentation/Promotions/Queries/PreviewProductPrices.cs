using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

namespace OrderPro.Modules.Engagement.Presentation.Promotions;

internal sealed class PreviewProductPrices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/promotions/price-previews", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid userId = Guid.Empty;
            if (request.CustomerId is Guid customerId && customerId != Guid.Empty
                && !CurrentUser.TryGetId(claims, out userId))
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
                    request.VendorId,
                    request.CouponCodes ?? [],
                    request.StoreId,
                    userId,
                    ResolveAudienceFromServer: request.CustomerId is Guid scopedCustomer && scopedCustomer != Guid.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPromotionsRead)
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
        public Guid? StoreId { get; init; }
        public IReadOnlyList<string>? CouponCodes { get; init; }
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
