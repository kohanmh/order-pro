using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCartDiscountSuggestions;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class GetCartDiscountSuggestions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/carts/{id:guid}/discount-suggestions", async (
            Guid id,
            Guid? paymentMethodId,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid userId)
                || !CurrentUser.TryGetBearer(httpRequest, out string bearer))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<CartDiscountSuggestionResponse>> result = await sender.Send(
                new GetCartDiscountSuggestionsQuery(userId, id, bearer, paymentMethodId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .Produces<Result<IReadOnlyList<CartDiscountSuggestionResponse>>>(
            StatusCodes.Status200OK,
            "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }
}
