using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;

namespace OrderPro.Modules.Engagement.Application.Banners.Commands.UploadBannerMedia;

internal sealed class UploadBannerMediaCommandHandler(IPushMediaStore mediaStore)
    : ICommandHandler<UploadBannerMediaCommand, PushMediaSaveResult>
{
    public Task<Result<PushMediaSaveResult>> Handle(
        UploadBannerMediaCommand request,
        CancellationToken cancellationToken) =>
        mediaStore.SaveBannerImageAsync(request.Content ?? [], request.FileName, cancellationToken);
}
