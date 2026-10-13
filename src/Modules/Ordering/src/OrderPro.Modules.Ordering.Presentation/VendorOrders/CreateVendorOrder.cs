using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.VendorOrders;
using OrderPro.Modules.Ordering.Application.VendorOrders.Commands.CreateVendorOrder;

namespace OrderPro.Modules.Ordering.Presentation.VendorOrders;

internal sealed class CreateVendorOrder : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/admin/vendor-orders/", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out _))
            {
                return Results.Unauthorized();
            }

            var command = new CreateVendorOrderCommand(
                request.OrderId,
                request.VendorBranchId,
                request.PaymentMethodId,
                request.DeliveryMethodId,
                request.SubtotalMinorUnits,
                request.Notes,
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
        public Guid OrderId { get; init; }
        public Guid VendorBranchId { get; init; }
        public Guid PaymentMethodId { get; init; }
        public Guid DeliveryMethodId { get; init; }
        public long SubtotalMinorUnits { get; init; }
        public string Notes { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
