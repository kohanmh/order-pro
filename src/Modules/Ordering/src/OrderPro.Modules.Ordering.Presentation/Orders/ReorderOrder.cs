using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Orders.Commands.ReorderOrder;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class ReorderOrder : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("orders/{orderId:guid}/reorder", async (
            Guid orderId,
            Request request,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            if (!CurrentUser.TryGetBearer(httpRequest, out string bearer))
            {
                return Results.Unauthorized();
            }

            Result<ReorderResultResponse> result = await sender.Send(
                new ReorderOrderCommand(
                    userId,
                    bearer,
                    orderId,
                    request.StoreId,
                    request.IdempotencyKey),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerOrdersRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }

    internal sealed class Request
    {
        public Guid StoreId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
