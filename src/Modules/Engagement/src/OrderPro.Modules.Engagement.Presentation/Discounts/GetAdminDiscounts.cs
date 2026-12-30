using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;
using OrderPro.Modules.Engagement.Application.Discounts.Shared;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class GetAdminDiscounts : IEndpoint
{
    private const string ReadCustomers = "customers-read";

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/admin/volume-discounts/customers", async (
            Guid? discountId, string? code, string? search, int? page, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<AudienceMember[]> result = await sender.Send(new GetVolumeCustomersQuery(discountId, code, search, page ?? 1), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetDiscounts, ReadCustomers)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);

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
            Guid? vendorId,
            bool? isActive,
            DateTime? activeFromUtc,
            DateTime? activeToUtc,
            string? planStatus,
            string? customerCode,
            string? sortBy,
            string? sortDirection,
            IAuthorizationService authorization,
            HttpContext context,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            bool volume = category == DiscountCategory.Volume;
            if (volume && customerCode is not null &&
                !(await authorization.AuthorizeAsync(context.User, context, ReadCustomers)).Succeeded)
            {
                return Results.Forbid();
            }

            Result<PaginatedResult<GetAdminDiscountsResponse>> result = await sender.Send(
                new GetAdminDiscountsQuery(
                    page,
                    pageSize,
                    searchTerm ?? string.Empty,
                    category,
                    vendorId,
                    isActive,
                    activeFromUtc,
                    activeToUtc,
                    volume ? planStatus : null,
                    volume ? customerCode : null,
                    volume ? sortBy : null,
                    volume ? sortDirection : null),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetDiscounts)
        .Produces<Result<PaginatedResult<GetAdminDiscountsResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(tag);
    }
}

