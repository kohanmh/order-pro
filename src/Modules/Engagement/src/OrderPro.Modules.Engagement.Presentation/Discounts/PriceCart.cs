using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.PriceCart;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Application.Promotions.Queries.PreviewProductPrices;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class PriceCart : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/discounts/price-cart", async (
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

            Result<PriceCartResponse> result = await sender.Send(
                new PriceCartQuery(
                    request.PreviewItems ?? [],
                    request.Quote,
                    request.CustomerId,
                    request.CustomerCategoryIds ?? [],
                    request.StoreCategoryIds ?? [],
                    request.CouponCodes ?? [],
                    request.StoreId,
                    userId,
                    ResolveAudienceFromServer: request.CustomerId is Guid scopedCustomer && scopedCustomer != Guid.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }

    internal sealed class Request
    {
        public Guid? CustomerId { get; init; }
        public Guid? StoreId { get; init; }
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public IReadOnlyList<string>? CouponCodes { get; init; }
        public IReadOnlyList<PreviewProductPriceItem>? PreviewItems { get; init; }
        public QuoteDiscountsInput? Quote { get; init; }
    }
}
