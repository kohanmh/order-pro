using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListCampaignAssignments;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ListCampaignAssignmentRecords : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("marketing-intel/records/campaign-assignments", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<OperationalRecord>> result = await sender.Send(
                new ListOperationalCampaignAssignmentsQuery(),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
