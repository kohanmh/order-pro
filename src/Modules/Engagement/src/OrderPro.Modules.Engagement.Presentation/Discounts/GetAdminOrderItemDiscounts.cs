using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminOrderItemDiscounts;

namespace OrderPro.Modules.Engagement.Presentation.Discounts;

internal sealed class GetAdminOrderItemDiscounts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/admin/order-item-discounts", async (
            int page,
            int pageSize,
            string? searchTerm,
            DateTime? createdFromUtc,
            DateTime? createdToUtc,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<OrderItemGetAdminDiscountsResponse>> result =
                await sender.Send(
                    new GetAdminOrderItemDiscountsQuery(
                        page,
                        pageSize,
                        searchTerm ?? string.Empty,
                        AccessToken.From(httpContext),
                        createdFromUtc,
                        createdToUtc),
                    cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetDiscounts)
        .Produces<Result<PaginatedResult<OrderItemGetAdminDiscountsResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Discounts);
    }
}

