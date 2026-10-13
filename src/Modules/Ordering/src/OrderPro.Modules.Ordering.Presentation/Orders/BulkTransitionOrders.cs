using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Orders.Commands.BulkTransitionOrders;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class BulkTransitionOrders : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/orders/bulk-transition", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<BulkTransitionOrdersResponse> result = await sender.Send(
                new BulkTransitionOrdersCommand(
                    userId,
                    request.Action,
                    request.IdempotencyKey,
                    request.Reason,
                    request.Lines ?? []),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.TransitionOrders)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }

    internal sealed class Request
    {
        public string Action { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? Reason { get; init; }
        public IReadOnlyList<BulkTransitionLine>? Lines { get; init; }
    }
}
