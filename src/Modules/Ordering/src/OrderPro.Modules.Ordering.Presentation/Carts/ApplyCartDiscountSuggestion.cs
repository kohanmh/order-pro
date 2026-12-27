using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Commands.ApplyCartDiscountSuggestion;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class ApplyCartDiscountSuggestion : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/carts/{id:guid}/discount-suggestions/apply", async (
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
                new ApplyCartDiscountSuggestionCommand(
                    userId,
                    bearer,
                    id,
                    request.SuggestionId,
                    request.VendorBranchId,
                    request.ExpectedCartRowVersion,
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
        public Guid SuggestionId { get; init; }
        public Guid VendorBranchId { get; init; }
        public string ExpectedCartRowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
