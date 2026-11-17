using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.CreateBanner;

public sealed record CreateBannerCommand(
    string Title,
    string MediaObjectKey,
    string TargetPath,
    int SortOrder,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    string IdempotencyKey,
    IReadOnlyList<Guid>? CustomerIds = null,
    IReadOnlyList<Guid>? CustomerCategoryIds = null) : ICommand<Guid>;
