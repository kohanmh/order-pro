using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Carts.Commands.CheckoutCart;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class CheckoutCart : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/carts/{id:guid}/checkout", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid actorUserId)
                || !CurrentUser.TryGetId(claims, out Guid orderUserId)
                || !CurrentUser.TryGetBearer(httpRequest, out string bearer))
            {
                return Results.Unauthorized();
            }

            Guid? visitId = VisitorStoreSessionContract.TryRead(
                claims,
                out VisitorStoreSession visitorSession)
                    ? visitorSession.VisitId
                    : null;
            var command = new CheckoutCartCommand(
                    actorUserId,
                    orderUserId,
                    visitId,
                    bearer,
                    id,
                    request.PaymentMethodId,
                    request.DeliveryMethodId,
                    request.VendorId,
                    request.VendorBranchId,
                    request.Notes,
                    request.CartRowVersion,
                    request.IdempotencyKey);

            Result<CheckoutResponse> result = await sender.Send(command, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCheckoutWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }

    internal sealed class Request
    {
        public Guid PaymentMethodId { get; init; }
        public Guid DeliveryMethodId { get; init; }
        public Guid? VendorId { get; init; }
        public Guid? VendorBranchId { get; init; }
        public string? Notes { get; init; }
        public string CartRowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
