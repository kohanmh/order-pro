using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetActivePushSubscriptions;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetNotificationContacts;
using MediatR;
using Microsoft.Extensions.Options;

namespace OrderPro.Modules.Identity.Presentation.PushSubscriptions;

internal sealed class GetActivePushSubscriptions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("identity/internal/push-subscriptions", async (
            Guid? afterId,
            int? take,
            HttpContext httpContext,
            IOptions<IdentityInternalOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result<IReadOnlyList<PushSubscriptionResponse>> result = await sender.Send(
                new GetActivePushSubscriptionsQuery(afterId ?? Guid.Empty, take ?? 1000),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Push);
    }
}
