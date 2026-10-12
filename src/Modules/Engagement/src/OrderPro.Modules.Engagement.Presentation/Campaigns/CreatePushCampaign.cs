using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.CreatePushCampaign;

namespace OrderPro.Modules.Engagement.Presentation.Campaigns;

internal sealed class CreatePushCampaign : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("engagement/admin/push-campaigns", async (
            Request request,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(httpContext.User, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<Guid> result = await sender.Send(
                new CreatePushCampaignCommand(
                    actorId,
                    AccessToken.From(httpContext),
                    request.Title,
                    request.Body,
                    request.AudienceKind,
                    request.CustomerCategoryIds ?? [],
                    request.StoreCategoryIds ?? [],
                    request.TargetPath,
                    request.MediaObjectKey,
                    request.IdempotencyKey,
                    request.SegmentId,
                    request.ConfirmBroadcast),
                cancellationToken);

            return result.Match(id => Results.Created($"/engagement/admin/push-campaigns/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Manage)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Campaigns);
    }

    internal sealed class Request
    {
        public string Title { get; init; } = string.Empty;
        public string Body { get; init; } = string.Empty;
        public string AudienceKind { get; init; } = string.Empty;
        public IReadOnlyList<Guid>? CustomerCategoryIds { get; init; }
        public IReadOnlyList<Guid>? StoreCategoryIds { get; init; }
        public string TargetPath { get; init; } = string.Empty;
        public string? MediaObjectKey { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public Guid? SegmentId { get; init; }
        public bool ConfirmBroadcast { get; init; }
    }
}
