using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Campaigns.Commands.DeletePushCampaign;

namespace OrderPro.Modules.Engagement.Presentation.Campaigns;

internal sealed class DeletePushCampaign : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("engagement/admin/push-campaigns/{id:guid}", async (
            Guid id,
            string? idempotencyKey,
            string? rowVersion,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(httpContext.User, out _))
            {
                return Results.Unauthorized();
            }

            Result result = await sender.Send(
                new DeletePushCampaignCommand(id, rowVersion ?? string.Empty, idempotencyKey ?? string.Empty),
                cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Archive)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Campaigns);
    }
}
