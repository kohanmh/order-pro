using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;
using OrderPro.Modules.Engagement.Application.Notifications.Queries.GetNotification;

namespace OrderPro.Modules.Engagement.Presentation.Notifications;

internal sealed class GetNotification : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/notifications/{id:guid}", async (
            Guid id,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(httpContext.User, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<PushCampaignAdminResponse> result =
                await sender.Send(new GetNotificationQuery(id, actorId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<PushCampaignAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Notifications);
    }
}
