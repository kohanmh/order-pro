using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrder;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetOrders;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class GetOrder : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("orders/{orderId:guid}", async (
            Guid orderId,
            Guid? customerId,
            Guid? storeId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId)
                || !CurrentUser.TryGetTrustedId(claims, out Guid trustedUserId))
            {
                return Results.Unauthorized();
            }

            Result<OrderResponse> result = await sender.Send(
                new GetOrderQuery(
                    userId,
                    trustedUserId == userId ? null : trustedUserId,
                    orderId,
                    customerId,
                    storeId),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<OrderResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }
}
