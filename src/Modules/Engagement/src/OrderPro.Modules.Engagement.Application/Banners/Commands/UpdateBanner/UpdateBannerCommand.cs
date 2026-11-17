using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.UpdateBanner;

public sealed record UpdateBannerCommand(
    Guid Id,
    string Title,
    string MediaObjectKey,
    string TargetPath,
    int SortOrder,
    DateTime? StartsAtUtc,
    DateTime? EndsAtUtc,
    bool IsActive,
    string IdempotencyKey,
    string RowVersion,
    IReadOnlyList<Guid>? CustomerIds = null,
    IReadOnlyList<Guid>? CustomerCategoryIds = null) : ICommand;
