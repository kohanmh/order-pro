using System.Security.Claims;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.PublicApi;
using OrderPro.Modules.Notification.PublicApi;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueueSelfFollowup : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/self-followup", async (
            Request request,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            SelfFollowupEnqueuer enqueuer,
            CancellationToken cancellationToken) =>
        {
            string? subject = claims.FindFirst("sub")?.Value ?? claims.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!Guid.TryParse(subject, out Guid userId))
            {
                return Results.Unauthorized();
            }

            Result<SelfFollowupCounts> result = await enqueuer.EnqueueAsync(userId, Actor.Name(httpContext),
                new SelfFollowup(request.Title, request.Message, request.ClickPath, request.CorrelationId, request.IdempotencyKey),
                cancellationToken);
            return result.Match(
                counts => Results.Accepted(value: new { smsQueued = counts.SmsQueued, pushQueued = counts.PushQueued }),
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
