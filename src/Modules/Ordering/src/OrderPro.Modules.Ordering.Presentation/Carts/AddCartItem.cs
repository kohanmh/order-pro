using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.Carts;
using OrderPro.Modules.Ordering.Application.Carts.Commands.AddCartItem;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCart;

namespace OrderPro.Modules.Ordering.Presentation.Carts;

internal sealed class AddCartItem : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("ordering/carts/{id:guid}/items", async (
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

            var command = new AddCartItemCommand(
                    userId,
                    bearer,
                    id,
                    request.ProductId,
                    request.Quantity,
                    request.IdempotencyKey);

            Result<CartResponse> result = await sender.Send(command,cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerCartsWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Carts);
    }

    internal sealed class Request
    {
        public Guid ProductId { get; init; }
        public int Quantity { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
