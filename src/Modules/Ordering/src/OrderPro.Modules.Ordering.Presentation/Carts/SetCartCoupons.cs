using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Commands.SetCartCoupons;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class SetCartCoupons : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("ordering/carts/{id:guid}/coupons", async (
            Guid id,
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

            Result<CartResponse> result = await sender.Send(
                new SetCartCouponsCommand(
                    userId,
                    id,
                    request.CouponCodes,
                    request.RowVersion,
                    request.IdempotencyKey,
                    bearer),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }

    internal sealed class Request
    {
        public IReadOnlyList<string> CouponCodes { get; init; } = [];
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
