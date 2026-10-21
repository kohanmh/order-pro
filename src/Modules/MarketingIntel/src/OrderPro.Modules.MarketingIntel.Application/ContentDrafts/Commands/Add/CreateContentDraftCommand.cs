using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Add;

public sealed record CreateContentDraftCommand(
    Guid CampaignId,
    string Title,
    string? Body,
    Guid? CreatedBy = null) : ICommand<Guid>;
