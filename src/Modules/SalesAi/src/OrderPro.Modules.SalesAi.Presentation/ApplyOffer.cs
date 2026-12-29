using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;
using MediatR;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class ApplyOffer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/offers/{id:guid}/apply", async (
            Guid id,
            ApplyOfferBody body,
            ClaimsPrincipal claims,
            ICustomerDirectoryClient customers,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!await customers.CanAccessStoreAsync(body.CustomerId, body.StoreId, cancellationToken))
            {
                return Results.Forbid();
            }

            Result result = await sender.Send(
                new ApplyOfferToCartCommand(
                    id,
                    body.StoreId,
                    body.IdempotencyKey,
                    body.CustomerId,
                    claims.GetUserId(),
                    VisitorSession: true),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class ApplyOfferBody
    {
        public Guid StoreId { get; init; }
        public Guid CustomerId { get; init; }
        public string? IdempotencyKey { get; init; }
    }
}
