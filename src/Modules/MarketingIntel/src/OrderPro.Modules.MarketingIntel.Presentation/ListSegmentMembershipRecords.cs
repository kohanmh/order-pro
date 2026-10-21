using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries.ListSegmentMemberships;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ListSegmentMembershipRecords : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("marketing-intel/records/segment-memberships", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<OperationalRecord>> result = await sender.Send(
                new ListOperationalSegmentMembershipsQuery(),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
