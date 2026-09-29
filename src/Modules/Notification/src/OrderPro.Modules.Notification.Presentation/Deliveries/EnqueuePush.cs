using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;
using MediatR;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueuePush : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/push", async (
            Request request,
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
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(count => Results.Accepted(value: new { queued = count }), ApiResults.Problem);
        })
        .RequireAuthorization()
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
    }
}
