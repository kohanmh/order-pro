using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class GetCartDiscountSuggestions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/carts/{id:guid}/discount-suggestions", async (
            Guid id,
            Guid? paymentMethodId,
            Guid? vendorBranchId,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryReadOrderingCaller(
                    claims,
                    out Guid userId,
                    out Guid pricingUserId,
                    out bool isVisitorSession,
                    out _)
                || !CurrentUser.TryGetBearer(httpRequest, out string bearer))
            {
                return Results.Unauthorized();
            }

            Result<CartDiscountSuggestionsPageResponse> result = await sender.Send(
                new GetCartDiscountSuggestionsQuery(
                    userId,
                    id,
                    bearer,
                    paymentMethodId,
                    vendorBranchId,
                    PricingUserId: pricingUserId,
                    IsVisitorSession: isVisitorSession),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .Produces<Result<CartDiscountSuggestionsPageResponse>>(
            StatusCodes.Status200OK,
            "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }
}
