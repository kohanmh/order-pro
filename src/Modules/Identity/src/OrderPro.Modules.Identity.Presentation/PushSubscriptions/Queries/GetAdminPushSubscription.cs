using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Identity.Application.PushSubscriptions.Queries.GetAdminPushSubscription;

namespace OrderPro.Modules.Identity.Presentation.PushSubscriptions;

internal sealed class GetAdminPushSubscription : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapIdentityAdminApi().MapGet("push-subscriptions/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PushSubscriptionAdminResponse> result =
                await sender.Send(new GetAdminPushSubscriptionQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PushSubscriptionAdminResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
