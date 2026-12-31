using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueOtp;
using MediatR;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueueOtp : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/otp", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(
                new EnqueueOtpCommand([request.Mobile], request.Code, request.IdempotencyKey),
                cancellationToken);
            return result.Match(count => Results.Accepted(value: new { queued = count }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Send)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Notification);
    }

    internal sealed class Request
    {
        public string Mobile { get; init; } = string.Empty;
        public IReadOnlyCollection<string>? Mobiles { get; init; }
        public string Code { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
