using OrderPro.Modules.Notification.Application.Abstractions.Channels;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class GetVapidPublicKey : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("notification/vapid-public-key", (IVapidPublicKey key) =>
            Results.Ok(new { publicKey = key.Value }))
            .AllowAnonymous()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Notification);
    }
}
