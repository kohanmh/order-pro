using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.ContentDrafts.Commands.Update;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class UpdateContentDraft : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("marketing-intel/drafts/{id:guid}", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateContentDraftCommand(id, body.CampaignId, body.Title, body.Body, body.PolicyFlagsJson),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid CampaignId { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Body { get; init; }
        public string? PolicyFlagsJson { get; init; }
    }
}
