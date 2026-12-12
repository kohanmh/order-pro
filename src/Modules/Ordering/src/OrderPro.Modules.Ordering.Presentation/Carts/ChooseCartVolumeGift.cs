using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Commands.ChooseCartVolumeGift;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class ChooseCartVolumeGift : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/carts/{id:guid}/volume-gifts", async (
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

            Result result = await sender.Send(
                new ChooseCartVolumeGiftCommand(
                    userId,
                    bearer,
                    id,
                    request.VendorBranchId,
                    request.DiscountId,
                    request.OptionId,
                    request.Waived,
                    request.CartRowVersion,
                    request.PaymentMethodId,
                    request.TierId,
                    pricingUserId,
                    isVisitorSession),
                cancellationToken);
            return result.Match(Results.NoContent, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCheckoutWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }

    internal sealed class Request
    {
        public Guid VendorBranchId { get; init; }
        public Guid DiscountId { get; init; }
        public Guid? OptionId { get; init; }
        public bool Waived { get; init; }
        public string CartRowVersion { get; init; } = string.Empty;
        public Guid? PaymentMethodId { get; init; }
        public Guid? TierId { get; init; }
    }
}
