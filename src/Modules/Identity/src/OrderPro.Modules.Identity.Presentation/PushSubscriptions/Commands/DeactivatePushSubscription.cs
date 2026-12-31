using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Commands.DeactivatePushSubscription;
using MediatR;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Identity.Presentation.PushSubscriptions;

internal sealed class DeactivatePushSubscription : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("identity/internal/push-subscriptions/{id:guid}/deactivate", async (
            Guid id,
            HttpContext httpContext,
            IOptions<IdentityInternalOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result result = await sender.Send(new DeactivatePushSubscriptionCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Push);
    }
}
