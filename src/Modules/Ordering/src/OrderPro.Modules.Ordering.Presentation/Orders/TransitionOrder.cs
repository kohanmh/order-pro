using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Orders.Commands.TransitionOrder;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class TransitionOrder : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("orders/transition", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<OrderStateResponse> result = await sender.Send(
                new TransitionOrderCommand(
                    userId,
                    request.OrderId,
                    request.Action,
                    request.RowVersion,
                    request.IdempotencyKey,
                    request.Reason),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.TransitionOrders)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }

    internal sealed class Request
    {
        public Guid OrderId { get; init; }
        public string Action { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? Reason { get; init; }
    }
}
