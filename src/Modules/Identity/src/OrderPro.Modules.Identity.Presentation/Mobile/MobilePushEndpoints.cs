using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.RegisterPushSubscription;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.UnsubscribePush;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.Mobile;

internal sealed class MobilePushEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/push/subscribe", async (
            SubscribeBody body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new RegisterPushSubscriptionCommand(
                    claims.GetUserId(),
                    body.Endpoint,
                    body.Keys?.P256dh ?? body.P256dh ?? string.Empty,
                    body.Keys?.Auth ?? body.Auth ?? string.Empty),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.CustomerPushWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Push);

        app.MapPost("mobile/push/unsubscribe", async (
            UnsubscribeBody body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UnsubscribePushCommand(claims.GetUserId(), body.Endpoint),
                cancellationToken);
            return result.Match(() => Results.Ok(new { success = true }), ApiResults.Problem);
        })
        .RequireAuthorization(PermissionCode.CustomerPushWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Push);
    }

    internal sealed class SubscribeBody
    {
        public string Endpoint { get; init; } = string.Empty;
        public string? P256dh { get; init; }
        public string? Auth { get; init; }
        public PushKeys? Keys { get; init; }
    }

    internal sealed class PushKeys
    {
        public string P256dh { get; init; } = string.Empty;
        public string Auth { get; init; } = string.Empty;
    }

    internal sealed class UnsubscribeBody
    {
        public string Endpoint { get; init; } = string.Empty;
    }
}
