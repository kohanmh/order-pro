using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Commands.RepriceCart;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class RepriceCart : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/carts/{id:guid}/reprice", async (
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

            Result<CartResponse> result = await sender.Send(
                new RepriceCartCommand(
                    userId,
                    bearer,
                    id,
                    request.VendorBranchId,
                    request.IdempotencyKey,
                    pricingUserId,
                    isVisitorSession),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }

    internal sealed class Request
    {
        public Guid? VendorBranchId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
