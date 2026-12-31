using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;
using OrderPro.Modules.Notification.Domain.Deliveries;
using MediatR;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueueSms : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/sms", async (
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(
                new EnqueueSmsCommand(
                    request.UserIds,
                    request.Mobiles,
                    request.Message,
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
        public IReadOnlyList<string>? Mobiles { get; init; }
        public string Message { get; init; } = string.Empty;
        public string? CorrelationId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public NotificationPurpose Purpose { get; init; } = NotificationPurpose.Marketing;
    }
}
