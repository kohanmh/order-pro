using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.VendorOrders;
using OrderPro.Modules.Ordering.Application.VendorOrders.Commands.TransitionVendorOrder;

namespace OrderPro.Modules.Ordering.Presentation.VendorOrders;

internal sealed class TransitionVendorOrder : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/vendor-orders/{id:guid}/transition", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out _))
            {
                return Results.Unauthorized();
            }

            var command = new TransitionVendorOrderCommand(
                id,
                request.Action,
                request.RowVersion,
                request.IdempotencyKey);

            Result<VendorOrderResponse> result = await sender.Send(command, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.TransitionOrders)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorOrders);
    }

    internal sealed class Request
    {
        public string Action { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
