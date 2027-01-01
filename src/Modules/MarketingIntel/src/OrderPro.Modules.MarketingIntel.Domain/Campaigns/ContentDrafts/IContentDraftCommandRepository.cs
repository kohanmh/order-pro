using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.MarketingIntel.Domain.Campaigns;

public interface IContentDraftCommandRepository : IGenericCommandRepository<ContentDraft, Guid>;
