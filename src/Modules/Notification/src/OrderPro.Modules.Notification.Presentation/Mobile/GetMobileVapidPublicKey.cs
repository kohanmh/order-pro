using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Notification.Application.Abstractions.Channels;

namespace OrderPro.Modules.Notification.Presentation.Mobile;

internal sealed class GetMobileVapidPublicKey : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("mobile/push/vapid-public-key", (IVapidPublicKey key) =>
            Results.Ok(new { publicKey = key.Value }))
            .AllowAnonymous()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Notification);
    }
}
