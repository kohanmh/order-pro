using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands;

public sealed record ApproveIntelCampaignCommand(Guid Id, Guid ApproverId) : ICommand;
