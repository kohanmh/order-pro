using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;
using OrderPro.Modules.Notification.Domain.Deliveries;
using MediatR;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueuePush : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/push", async (
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(
                new EnqueuePushCommand(
                    request.UserIds,
                    request.Broadcast,
                    request.Title,
                    request.Body,
                    request.ClickPath,
                    request.MediaPath,
                    request.CorrelationId,
                    request.IdempotencyKey,
                    request.Purpose,
                    Actor.Name(httpContext)),
                cancellationToken);
            return result.Match(count => Results.Accepted(value: new { queued = count }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Send)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Notification);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? UserIds { get; init; }
        public bool Broadcast { get; init; }
        public string Title { get; init; } = string.Empty;
        public string Body { get; init; } = string.Empty;
        public string? ClickPath { get; init; }
        public string? MediaPath { get; init; }
        public string? CorrelationId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public NotificationPurpose Purpose { get; init; } = NotificationPurpose.Marketing;
    }
}
