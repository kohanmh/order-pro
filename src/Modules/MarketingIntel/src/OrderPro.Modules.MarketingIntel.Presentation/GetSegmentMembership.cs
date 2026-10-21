using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.SegmentMemberships.Queries.GetSegmentMembership;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class GetSegmentMembership : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("marketing-intel/segment-memberships/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SegmentMembershipResponse> result = await sender.Send(
                new GetSegmentMembershipQuery(id),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
