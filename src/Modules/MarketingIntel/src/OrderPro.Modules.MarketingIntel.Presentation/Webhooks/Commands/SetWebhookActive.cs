using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.SetWebhookActive;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class SetWebhookActive : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("marketing-intel/webhooks/{id:guid}/activate", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new SetWebhookActiveCommand(id, body.IsActive),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageWebhooks)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public bool IsActive { get; init; }
    }
}
