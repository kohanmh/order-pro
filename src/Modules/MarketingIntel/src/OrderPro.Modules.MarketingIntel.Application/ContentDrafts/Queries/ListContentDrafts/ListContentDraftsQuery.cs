using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Queries.ListContentDrafts;

public sealed record ListContentDraftsQuery(Guid CampaignId) : IQuery<IReadOnlyList<ListedDraft>>;
