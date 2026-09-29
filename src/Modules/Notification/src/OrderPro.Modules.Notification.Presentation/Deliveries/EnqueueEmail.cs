using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueEmail;
using MediatR;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueueEmail : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/email", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(
                new EnqueueEmailCommand(
                    request.UserIds,
                    request.Emails,
                    request.Subject,
                    request.Body,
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
        public IReadOnlyList<string>? Emails { get; init; }
        public string Subject { get; init; } = string.Empty;
        public string Body { get; init; } = string.Empty;
        public string? CorrelationId { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
