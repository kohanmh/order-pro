using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.RecordCampaignClick;

public sealed record RecordCampaignClickCommand(Guid CampaignId, Guid? UserId, Guid? ExecutionId) : ICommand<Guid>;
