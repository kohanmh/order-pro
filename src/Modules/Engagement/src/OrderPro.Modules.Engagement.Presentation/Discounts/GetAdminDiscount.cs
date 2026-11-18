using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscount;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class GetAdminDiscount : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        MapGet(app, "engagement/admin/discounts/{id:guid}", null);
        MapGet(app, "engagement/admin/product-discounts/{id:guid}", DiscountCategory.Product);
        MapGet(app, "engagement/admin/cart-discounts/{id:guid}", DiscountCategory.Cart);
        MapGet(app, "engagement/admin/volume-discounts/{id:guid}", DiscountCategory.Volume);
        MapGet(app, "engagement/admin/payment-discounts/{id:guid}", DiscountCategory.Payment);
        MapGet(app, "engagement/admin/combo-discounts/{id:guid}", DiscountCategory.Combo);
    }

    private static void MapGet(IEndpointRouteBuilder app, string path, DiscountCategory? category)
    {
        app.MapGet(path, async (
            Guid id,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<GetAdminDiscountResponse> result =
                await sender.Send(
                    new GetAdminDiscountQuery(id, AccessToken.From(httpContext), category),
                    cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetDiscounts)
        .Produces<Result<GetAdminDiscountResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }
}

