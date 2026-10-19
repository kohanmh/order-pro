using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateAdminOffer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/sales-ai/offers", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Guid productId = request.ProductId ?? Guid.Empty;
            Result<Guid> result = await sender.Send(
                new ProposeOfferCommand(
                    request.CustomerId,
                    productId,
                    request.OfferPriceMinorUnits,
                    request.PolicyId,
                    request.StoreId,
                    request.OpportunityId,
                    request.ListPriceMinorUnits,
                    request.DiscountPercent,
                    request.SuggestedQuantity <= 0 ? 1 : request.SuggestedQuantity),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid? ProductId { get; init; }
        public Guid? PolicyId { get; init; }
        public Guid? StoreId { get; init; }
        public Guid? OpportunityId { get; init; }
        public decimal OfferPriceMinorUnits { get; init; }
        public decimal? ListPriceMinorUnits { get; init; }
        public decimal? DiscountPercent { get; init; }
        public int SuggestedQuantity { get; init; }
    }
}
