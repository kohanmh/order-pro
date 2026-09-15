using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.DeletePushCampaign;

public sealed record DeletePushCampaignCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
