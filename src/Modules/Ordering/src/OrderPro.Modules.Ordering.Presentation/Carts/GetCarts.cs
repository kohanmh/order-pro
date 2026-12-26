using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class GetCarts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/carts/", async (
            Guid storeId,
            string? searchTerm,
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

            Result<IReadOnlyList<CartListItemResponse>> result =
                await sender.Send(new GetCartsQuery(userId, storeId, bearer, searchTerm ?? string.Empty), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .Produces<Result<IReadOnlyList<CartListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }
}
