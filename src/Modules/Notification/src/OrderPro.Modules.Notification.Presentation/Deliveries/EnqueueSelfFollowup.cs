using System.Security.Claims;
using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueSms;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueueSelfFollowup : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/self-followup", async (
            Request request,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string? subject = claims.FindFirst("sub")?.Value
                ?? claims.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(subject, out Guid userId))
            {
                return Results.Unauthorized();
            }
            string actor = Actor.Name(httpContext);
            Result<int> sms = await sender.Send(
                new EnqueueSmsCommand(
                    [userId],
                    null,
                    request.Message,
                    request.CorrelationId,
                    $"{request.IdempotencyKey}-sms",
                    NotificationPurpose.Transactional,
                    actor),
                cancellationToken);
            if (sms.IsFailure)
            {
                return ApiResults.Problem(sms);
            }

            Result<int> push = await sender.Send(
                new EnqueuePushCommand(
                    [userId],
                    false,
                    request.Title,
                    request.Message,
                    request.ClickPath,
                    null,
                    request.CorrelationId,
                    $"{request.IdempotencyKey}-push",
                    NotificationPurpose.Transactional,
                    actor),
                cancellationToken);
            return push.Match(
                count => Results.Accepted(value: new { smsQueued = sms.Value, pushQueued = count }),
                ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Notification);
    }

    internal sealed class Request
    {
        public string Title { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
        public string ClickPath { get; init; } = "/assistant/";
        public string? CorrelationId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
