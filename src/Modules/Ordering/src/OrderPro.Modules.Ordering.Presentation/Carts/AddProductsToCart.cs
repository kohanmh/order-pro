using System.Security.Claims;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddProductsToCart;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class AddProductsToCart : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/carts/add-products", async (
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

            Result<ReorderResultResponse> result = await sender.Send(
                new AddProductsToCartCommand(
                    userId,
                    bearer,
                    request.CustomerId,
                    request.StoreId,
                    request.Lines,
                    request.IdempotencyKey,
                    request.AllowPartialStockFailures,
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
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public IReadOnlyList<ProductCartLine> Lines { get; init; } = [];
        public string IdempotencyKey { get; init; } = string.Empty;
        /// <summary>
        /// When true (assistant "add available only"), insufficient stock skips the line.
        /// Default false keeps atomic rejection for other add-products consumers.
        /// </summary>
        public bool AllowPartialStockFailures { get; init; }
    }
}
