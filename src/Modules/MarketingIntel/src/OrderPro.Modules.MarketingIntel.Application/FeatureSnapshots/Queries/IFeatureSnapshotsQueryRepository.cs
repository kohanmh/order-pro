using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshot;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries.GetFeatureSnapshots;
using OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.ReadModels;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

namespace OrderPro.Modules.MarketingIntel.Application.FeatureSnapshots.Queries;

public interface IFeatureSnapshotsQueryRepository : IQueryRepository
{
    Task<GetFeatureSnapshotRow?> GetFeatureSnapshotAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<GetFeatureSnapshotsRow> Rows)> GetFeatureSnapshotsAsync(string? search, int page, int pageSize, bool hasCustomerMatch, Guid[] matchedCustomerIds, CancellationToken cancellationToken);
}
