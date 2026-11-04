using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands;

public sealed record StopIntelCampaignCommand(Guid Id) : ICommand;
