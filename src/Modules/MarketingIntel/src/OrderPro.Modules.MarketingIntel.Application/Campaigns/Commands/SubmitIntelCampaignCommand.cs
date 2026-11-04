using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands;

public sealed record SubmitIntelCampaignCommand(Guid Id) : ICommand;
