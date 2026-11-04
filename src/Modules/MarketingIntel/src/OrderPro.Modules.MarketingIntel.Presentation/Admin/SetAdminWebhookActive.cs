using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.SetWebhookActive;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class SetAdminWebhookActive : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/webhooks/{id:guid}/activate", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(new SetWebhookActiveCommand(id, body.IsActive), cancellationToken);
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
