using MediatR;
using Microsoft.Extensions.Options;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.Abstractions.Security;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueuePush;
using OrderPro.Modules.Notification.Domain.Deliveries;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueueInternalPush : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/internal/push", async (
            Request request,
            HttpContext httpContext,
            IOptions<NotificationInternalOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result<int> result = await sender.Send(
                new EnqueuePushCommand(
                    request.UserIds,
                    false,
                    request.Title,
                    request.Body,
                    request.ClickPath,
                    null,
                    request.CorrelationId,
                    request.IdempotencyKey,
                    NotificationPurpose.Transactional,
                    "fieldsales-gps-reminder"),
                cancellationToken);
            return result.Match(count => Results.Accepted(value: new { queued = count }), ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Notification);
    }

    internal sealed class Request
    {
        public IReadOnlyList<Guid>? UserIds { get; init; }
        public string Title { get; init; } = string.Empty;
        public string Body { get; init; } = string.Empty;
        public string ClickPath { get; init; } = "/";
        public string? CorrelationId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
