using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Commands.PreviewCheckout;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class PreviewCheckout : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/carts/{id:guid}/checkout/preview", async (
            Guid id,
            Request request,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryReadOrderingCaller(
                    claims, out Guid userId, out Guid pricingUserId, out bool isVisitorSession, out _)
                || !CurrentUser.TryGetBearer(httpRequest, out string bearer))
            {
                return Results.Unauthorized();
            }

            Result<CheckoutPreviewResponse> result = await sender.Send(
                new PreviewCheckoutCommand(
                    userId,
                    bearer,
                    id,
                    request.VendorId,
                    request.VendorBranchId,
                    request.PaymentMethodId,
                    request.DeliveryMethodId,
                    request.MethodsOnly,
                    pricingUserId,
                    isVisitorSession),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCheckoutWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }

    internal sealed class Request
    {
        public Guid? VendorId { get; init; }
        public Guid? VendorBranchId { get; init; }
        public Guid? PaymentMethodId { get; init; }
        public Guid? DeliveryMethodId { get; init; }
        public bool MethodsOnly { get; init; }
    }
}
