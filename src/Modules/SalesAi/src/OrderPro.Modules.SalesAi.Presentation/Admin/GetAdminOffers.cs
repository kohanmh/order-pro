using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;
internal sealed class GetAdminOffers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/sales-ai/offers", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedOffer>> result = await sender.Send(new ListOffersQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
