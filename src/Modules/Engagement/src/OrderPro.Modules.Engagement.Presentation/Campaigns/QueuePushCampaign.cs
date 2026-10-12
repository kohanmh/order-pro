using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.QueuePushCampaign;

namespace OrderPro.Modules.Engagement.Presentation.Campaigns;

internal sealed class QueuePushCampaign : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/admin/push-campaigns/{id:guid}/queue", async (
            Guid id,
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(httpContext.User, out _))
            {
                return Results.Unauthorized();
            }

            Result result = await sender.Send(
                new QueuePushCampaignCommand(id, request.IdempotencyKey, request.RowVersion ?? string.Empty, AccessToken.From(httpContext)),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.PushSend)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Campaigns);
    }

    internal sealed class Request
    {
        public string IdempotencyKey { get; init; } = string.Empty;
        public string? RowVersion { get; init; }
    }
}
