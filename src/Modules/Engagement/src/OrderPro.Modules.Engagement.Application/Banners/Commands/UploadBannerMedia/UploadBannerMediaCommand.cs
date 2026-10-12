using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.UploadBannerMedia;

public sealed record UploadBannerMediaCommand(
    byte[] Content,
    string FileName) : ICommand<PushMediaSaveResult>;
