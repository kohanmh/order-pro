using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;
using MediatR;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateOffer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/offers", async (
            Request request,
            ClaimsPrincipal claims,
            ICustomerDirectoryClient customers,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!await customers.CanAccessStoreAsync(request.CustomerId, request.StoreId, cancellationToken))
            {
                return Results.Forbid();
            }

            Result<Guid> result = await sender.Send(
                new ProposeOfferCommand(
                    request.CustomerId,
                    request.ProductId,
                    request.Amount,
                    StoreId: request.StoreId,
                    UserId: claims.GetUserId(),
                    SuggestedQuantity: request.SuggestedQuantity,
                    Pitch: request.Pitch,
                    Reason: request.Reason,
                    VisitorSession: true),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid ProductId { get; init; }
        public decimal Amount { get; init; }
        public Guid StoreId { get; init; }
        public int SuggestedQuantity { get; init; } = 1;
        public string? Pitch { get; init; }
        public string? Reason { get; init; }
    }
}
