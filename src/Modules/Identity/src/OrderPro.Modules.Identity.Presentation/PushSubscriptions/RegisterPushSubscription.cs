using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.RegisterPushSubscription;
using MediatR;

namespace OrderPro.Modules.Identity.Presentation.PushSubscriptions;

internal sealed class RegisterPushSubscription : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("identity/push-subscriptions", async (
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new RegisterPushSubscriptionCommand(
                httpContext.User.GetUserId(),
                request.Endpoint,
                request.P256dh,
                request.Auth);
            Result<Guid> result = await sender.Send(command, cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Push);
    }

    internal sealed class Request
    {
        public string Endpoint { get; init; } = string.Empty;
        public string P256dh { get; init; } = string.Empty;
        public string Auth { get; init; } = string.Empty;
    }
}
