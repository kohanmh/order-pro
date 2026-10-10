using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.CreateBanner;

public sealed record CreateBannerCommand(
    string Title,
    string MediaObjectKey,
    string TargetPath,
    int SortOrder,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    bool IsActive,
    string IdempotencyKey,
    string AudienceJson = "{}") : ICommand<Guid>;
