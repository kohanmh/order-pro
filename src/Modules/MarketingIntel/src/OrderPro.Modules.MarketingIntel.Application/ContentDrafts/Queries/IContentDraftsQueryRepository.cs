using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.MarketingIntel.Application.Operational.Queries;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListContentDrafts;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListAdminContentDrafts;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.ReadModels;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries;

public interface IContentDraftsQueryRepository : IQueryRepository
{
    Task<(int TotalCount, IReadOnlyList<ListAdminContentDraftsRow> Rows)> ListAdminContentDraftsAsync(string? search, int page, int pageSize, bool hasUserMatch, Guid[] matchedUserIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<ListedDraft>> ListDraftsAsync(Guid campaignId, CancellationToken cancellationToken);

    Task<IReadOnlyList<OperationalRecord>> ListOperationalDraftsAsync(CancellationToken cancellationToken);
}
