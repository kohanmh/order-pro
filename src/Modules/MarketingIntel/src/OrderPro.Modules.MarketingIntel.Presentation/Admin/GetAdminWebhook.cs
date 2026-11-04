using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.ListWebhooks;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Queries.GetWebhook;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class GetAdminWebhook : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/webhooks/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ListedWebhook> result = await sender.Send(new GetWebhookQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
