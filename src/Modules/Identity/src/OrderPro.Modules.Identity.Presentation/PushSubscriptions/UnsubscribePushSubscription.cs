using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.UnsubscribePush;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.PushSubscriptions;

internal sealed class UnsubscribePushSubscription : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("identity/push-subscriptions/unsubscribe", async (
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new UnsubscribePushCommand(claims.GetUserId(), request.Endpoint), cancellationToken);
            return result.Match(() => Results.Ok(new { success = true }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Push);
    }

    internal sealed class Request
    {
        public string Endpoint { get; init; } = string.Empty;
    }
}
