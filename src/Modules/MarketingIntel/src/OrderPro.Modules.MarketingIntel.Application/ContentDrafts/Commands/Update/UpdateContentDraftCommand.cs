using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Update;

public sealed record UpdateContentDraftCommand(
    Guid Id,
    Guid CampaignId,
    string Title,
    string? Body,
    string? PolicyFlagsJson = null) : ICommand;
