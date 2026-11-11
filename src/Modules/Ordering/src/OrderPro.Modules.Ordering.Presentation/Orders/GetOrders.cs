using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class GetOrders : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("orders/", async (
            HttpRequest httpRequest,
            Guid? customerId,
            Guid? storeId,
            string? q,
            string? searchTerm,
            int? limit,
            string? cursor,
            string? status,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId)
                || !CurrentUser.TryGetTrustedId(claims, out Guid trustedUserId)
                || !CurrentUser.TryGetBearer(httpRequest, out string bearer))
            {
                return Results.Unauthorized();
            }

            (customerId, storeId, bool filterByCreator) =
                CurrentUser.GetOrderScope(claims, customerId, storeId);

            string? search = string.IsNullOrWhiteSpace(q) ? searchTerm : q;
            int requestedSize = limit ?? 0;
            if (requestedSize <= 0
                && int.TryParse(httpRequest.Query["limit"].ToString(), out int queried)
                && queried > 0)
            {
                requestedSize = queried;
            }

            (_, int pageSize, _) = PagingNormalizer.Normalize(1, requestedSize, string.Empty, 20);

            Result<GetOrdersPageResponse> result = await sender.Send(
                new GetOrdersQuery(
                    userId,
                    trustedUserId == userId ? null : trustedUserId,
                    customerId,
                    storeId,
                    filterByCreator,
                    bearer,
                    search,
                    pageSize,
                    cursor,
                    status),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerOrdersRead)
        .Produces<Result<GetOrdersPageResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }
}
