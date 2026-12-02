using System.Security.Claims;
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
        app.MapGet("orders", async (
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
            (customerId, storeId, bool filterByCreator) = CurrentUser.GetOrderScope(claims, customerId, storeId);

            string? search = string.IsNullOrWhiteSpace(q) ? searchTerm : q;

            var query = new GetOrdersQuery(
                userId,
                trustedUserId == userId ? null : trustedUserId,
                customerId,
                storeId,
                filterByCreator,
                bearer,
                search,
                limit ?? 0,
                cursor,
                status);
            Result<GetOrdersPageResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerOrdersRead)
        .Produces<Result<GetOrdersPageResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }
}
