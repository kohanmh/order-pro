using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class GetAdminDiscounts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        MapList(app, "engagement/admin/discounts", null, Tags.Discounts);
        MapList(app, "engagement/admin/product-discounts", DiscountCategory.Product, Tags.Discounts);
        MapList(app, "engagement/admin/cart-discounts", DiscountCategory.Cart, Tags.Discounts);
        MapList(app, "engagement/admin/volume-discounts", DiscountCategory.Volume, Tags.Discounts);
        MapList(app, "engagement/admin/payment-discounts", DiscountCategory.Payment, Tags.Discounts);
        MapList(app, "engagement/admin/combo-discounts", DiscountCategory.Combo, Tags.Discounts);
    }

    private static void MapList(
        IEndpointRouteBuilder app,
        string path,
        DiscountCategory? category,
        string tag)
    {
        app.MapGet(path, async (
            int page,
            int pageSize,
            string? searchTerm,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<DiscountAdminResponse>> result = await sender.Send(
                new GetAdminDiscountsQuery(
                    page,
                    pageSize,
                    searchTerm ?? string.Empty,
                    category,
                    AccessToken.From(httpContext)),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetDiscounts)
        .Produces<Result<PaginatedResult<DiscountAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(tag);
    }
}
