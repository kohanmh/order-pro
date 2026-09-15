using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.ArchiveBanner;

public sealed record ArchiveBannerCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
