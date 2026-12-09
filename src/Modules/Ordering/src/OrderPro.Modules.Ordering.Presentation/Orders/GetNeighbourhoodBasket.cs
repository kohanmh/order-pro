using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetNeighbourhoodBasket;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class GetNeighbourhoodBasket : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("orders/neighbourhood-basket", async (
            Guid customerId,
            Guid storeId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<TypicalBasketLineResponse>> result = await sender.Send(
                new GetNeighbourhoodBasketQuery(userId, customerId, storeId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerOrdersRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }
}
