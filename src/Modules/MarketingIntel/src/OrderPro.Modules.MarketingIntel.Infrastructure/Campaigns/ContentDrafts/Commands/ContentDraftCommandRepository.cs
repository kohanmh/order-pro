using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;

namespace OrderPro.Modules.MarketingIntel.Infrastructure.Campaigns.ContentDrafts.Commands;

internal sealed class ContentDraftCommandRepository(CommandRepositoryContext<MarketingIntelDbContext> context)
    : GenericCommandRepository<ContentDraft, Guid, MarketingIntelDbContext>(context), IContentDraftCommandRepository;
