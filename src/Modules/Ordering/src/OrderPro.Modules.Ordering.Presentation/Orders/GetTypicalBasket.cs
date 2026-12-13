using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetTypicalBasket;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class GetTypicalBasket : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("orders/typical-basket", async (
            Guid? customerId,
            Guid? storeId,
            int? periodDays,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetTrustedId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<TypicalBasketLineResponse>> result = await sender.Send(
                new GetTypicalBasketQuery(userId, customerId, storeId, periodDays),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerOrdersRead)
        .Produces<Result<IReadOnlyList<TypicalBasketLineResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }
}
