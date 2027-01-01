using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.ProcessCampaignExecutions;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ProcessCampaignExecutions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/campaigns/process-executions", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<int> result = await sender.Send(new ProcessCampaignExecutionsCommand(), cancellationToken);
            return result.Match(count => Results.Ok(new { processed = count }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
