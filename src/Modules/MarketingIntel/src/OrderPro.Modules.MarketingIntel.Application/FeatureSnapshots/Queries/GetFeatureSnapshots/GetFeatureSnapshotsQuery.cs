using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;

public sealed record GetFeatureSnapshotsQuery(int Page, int PageSize)
    : IQuery<PaginatedResult<FeatureSnapshotItemResponse>>;
