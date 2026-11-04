using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.ProcessCampaignExecutions;

public sealed record ProcessCampaignExecutionsCommand : ICommand<int>;
