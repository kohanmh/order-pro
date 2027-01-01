using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Campaigns.Commands.RecordCampaignClick;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class RecordCampaignClick : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/campaigns/{id:guid}/click", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new RecordCampaignClickCommand(id, body.UserId, body.ExecutionId),
                cancellationToken);
            return result.Match(eventId => Results.Ok(new { id = eventId }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid? UserId { get; init; }
        public Guid? ExecutionId { get; init; }
    }
}
