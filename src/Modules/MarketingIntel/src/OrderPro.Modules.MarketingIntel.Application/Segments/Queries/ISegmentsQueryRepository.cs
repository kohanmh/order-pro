using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.ListSegments;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegment;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.SearchAdminSegments;
using OrderPro.Modules.MarketingIntel.Application.Segments.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Queries;

public interface ISegmentsQueryRepository : IQueryRepository
{
    Task<GetAdminSegmentRow?> GetAdminSegmentAsync(Guid id, CancellationToken cancellationToken);

    Task<(int TotalCount, IReadOnlyList<GetAdminSegmentsRow> Rows)> GetAdminSegmentsAsync(string? search, int page, int pageSize, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<SearchAdminSegmentsRow>> SearchAdminSegmentsAsync(string? search, DateTime? createdAtUtc, Guid? cursorId, int take, CancellationToken cancellationToken);

    Task<IReadOnlyList<ListedSegment>> ListSegmentsAsync(CancellationToken cancellationToken);
}
