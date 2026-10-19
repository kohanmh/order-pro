using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ExpireOffer;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class ExpireOffer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/offers/{id:guid}/expire", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ExpireOfferCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
