using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.CreatePushCampaign;

public sealed record CreatePushCampaignCommand(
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
    Guid? SegmentId,
    bool ConfirmBroadcast) : ICommand<Guid>;
