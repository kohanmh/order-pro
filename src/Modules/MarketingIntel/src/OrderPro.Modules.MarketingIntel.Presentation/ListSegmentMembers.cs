using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Queries;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ListSegmentMembers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("marketing-intel/segments/{id:guid}/members", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(
                new ListSegmentMembersQuery(id),
                cancellationToken);
            return result.Match(ids => Results.Ok(new { userIds = ids }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
