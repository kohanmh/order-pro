using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Webhooks.Commands.CreateOutboundWebhooks;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class CreateOutboundWebhook : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/webhooks", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new CreateOutboundWebhookCommand(body.Name, body.Destination, body.Secret, body.EventsJson),
                cancellationToken);
            return result.Match(webhookId => Results.Ok(new { id = webhookId }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageWebhooks)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Destination { get; init; } = string.Empty;
        public string Secret { get; init; } = string.Empty;
        public string? EventsJson { get; init; }
    }
}
