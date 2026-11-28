using OrderPro.Modules.Engagement.Domain.PushCampaigns;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.UploadPushMedia;

internal sealed class UploadPushMediaCommandHandler(IPushMediaStore mediaStore)
    : ICommandHandler<UploadPushMediaCommand, PushMediaSaveResult>
{
    public async Task<Result<PushMediaSaveResult>> Handle(
        UploadPushMediaCommand request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.MediaType, true, out PushMediaKind kind) || kind == PushMediaKind.None)
        {
            return Result.Failure<PushMediaSaveResult>(CampaignErrors.MediaTypeRequired);
        }

        return await mediaStore.SaveAsync(
            kind,
            request.Content ?? [],
            request.FileName,
            request.Poster ?? [],
            request.PosterName,
            cancellationToken);
    }
}
