using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Queries;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ListScores : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("marketing-intel/scores", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedScoreRow>> result = await sender.Send(
                new ListAllScoresQuery(),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
