using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.UpdatePushCampaign;

public sealed record UpdatePushCampaignCommand(
    Guid Id,
    Guid ActorId,
    string AccessToken,
    string Title,
    string Body,
    string AudienceKind,
    IReadOnlyList<Guid> CustomerCategoryIds,
    IReadOnlyList<Guid> StoreCategoryIds,
    string TargetPath,
    string? MediaObjectKey,
    string IdempotencyKey,
    string RowVersion,
    Guid? SegmentId,
    bool ConfirmBroadcast) : ICommand;
