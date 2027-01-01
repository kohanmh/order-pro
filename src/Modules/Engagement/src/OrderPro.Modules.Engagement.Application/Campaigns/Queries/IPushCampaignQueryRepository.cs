using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Queries;

internal interface IPushCampaignQueryRepository : IQueryRepository
{
    Task<PushCampaignAdminRow?> GetDetailAsync(Guid id, CancellationToken cancellationToken);
    Task<(int TotalCount, IReadOnlyList<PushCampaignAdminRow> Items)> GetPageAsync(string term, int page, int pageSize, string? status, DateTime? createdFromUtc, DateTime? createdToUtc, CancellationToken cancellationToken);
    Task<CampaignAudienceRow?> GetAudienceAsync(Guid id, CancellationToken cancellationToken);
}

internal sealed record CampaignAudienceRow(Guid Id, string AudienceKind, string AudienceSpecification);