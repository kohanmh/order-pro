using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaign;
using OrderPro.Modules.Engagement.Application.Campaigns.Queries.GetAdminPushCampaigns;

namespace OrderPro.Modules.Engagement.Presentation.Campaigns;

internal sealed class GetAdminPushCampaign : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("engagement/admin/push-campaigns/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PushCampaignAdminResponse> result =
                await sender.Send(new GetAdminPushCampaignQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<PushCampaignAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Campaigns);
    }
}
