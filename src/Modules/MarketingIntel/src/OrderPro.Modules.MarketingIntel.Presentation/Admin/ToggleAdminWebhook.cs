using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.ToggleOutboundWebhook;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class ToggleAdminWebhook : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/webhooks/{id:guid}/toggle", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new ToggleOutboundWebhookCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageWebhooks)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
