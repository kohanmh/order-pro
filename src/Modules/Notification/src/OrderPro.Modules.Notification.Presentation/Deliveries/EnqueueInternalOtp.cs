using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Notification.Application.Abstractions.Security;
using OrderPro.Modules.Notification.Application.Deliveries.Commands.EnqueueOtp;
using MediatR;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Notification.Presentation.Deliveries;

internal sealed class EnqueueInternalOtp : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("notification/internal/otp", async (
            EnqueueOtp.Request request,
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
                new EnqueueOtpCommand(
                    request.Mobiles is { Count: > 0 } ? request.Mobiles : [request.Mobile],
                    request.Code,
                    request.IdempotencyKey),
                cancellationToken);
            return result.Match(count => Results.Accepted(value: new { queued = count }), ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Notification);
    }
}
