using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class ApplyOffer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/offers/{id:guid}/apply", async (
            Guid id,
            ApplyOfferBody body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ApplyOfferToCartCommand(id, body.StoreId, body.IdempotencyKey),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class ApplyOfferBody
    {
        public Guid? StoreId { get; init; }
        public string? IdempotencyKey { get; init; }
    }
}
