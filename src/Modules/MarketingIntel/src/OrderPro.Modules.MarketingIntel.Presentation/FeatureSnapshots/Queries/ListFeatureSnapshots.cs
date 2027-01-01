using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ListFeatureSnapshots : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        void MapList(string path) => app.MapGet(path, async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<FeatureSnapshotItemResponse>> result = await sender.Send(
                new GetFeatureSnapshotsQuery(request.Page, request.PageSize ?? 10, request.SearchTerm ?? ""),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);

        MapList("marketing-intel/feature-snapshots");
        MapList("admin/marketing-intel/feature-snapshots");
    }

    internal sealed class Request
    {
        public int Page { get; init; } = 1;
        public int? PageSize { get; init; } = 10;
        public string? SearchTerm { get; init; }
    }
}
