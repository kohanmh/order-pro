using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.QueuePushCampaign;

public sealed record QueuePushCampaignCommand(
    Guid Id,
    string IdempotencyKey,
    string RowVersion,
    string AccessToken) : ICommand;
