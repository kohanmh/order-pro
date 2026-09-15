using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Engagement.Application.Abstractions.Media;

namespace OrderPro.Modules.Engagement.Application.Campaigns.Commands.UploadPushMedia;

public sealed record UploadPushMediaCommand(
    string MediaType,
    byte[] Content,
    string FileName,
    byte[] Poster,
    string? PosterName) : ICommand<PushMediaSaveResult>;
