using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class ListAdminFeatureSnapshots : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/features/snapshots", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<FeatureSnapshotItemResponse>> result = await sender.Send(
                new GetFeatureSnapshotsQuery(request.Page, request.PageSize ?? 10),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public int Page { get; init; } = 1;
        public int? PageSize { get; init; } = 10;
    }
}
