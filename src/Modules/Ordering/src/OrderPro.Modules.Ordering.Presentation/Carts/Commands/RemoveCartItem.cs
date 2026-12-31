using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Commands.RemoveCartItem;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class RemoveCartItem : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("ordering/carts/{id:guid}/items/{itemId:guid}", async (
            Guid id,
            Guid itemId,
            string? key,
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
                new RemoveCartItemCommand(userId, bearer, id, itemId, key ?? string.Empty),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }
}
