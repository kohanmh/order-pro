using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using System.Text.Json.Serialization;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Events.Commands.TrackCustomerEvents;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class TrackCustomerEvent : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/events", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new TrackCustomerEventCommand(
                    body.Name,
                    body.CustomerId,
                    body.UserId,
                    body.PayloadJson,
                    body.EventKey,
                    body.StoreId,
                    body.SessionKey,
                    body.Source),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public Guid? CustomerId { get; init; }
        public Guid? UserId { get; init; }
        public string? PayloadJson { get; init; }
        public string? EventKey { get; init; }
        public Guid? StoreId { get; init; }
        public string? SessionKey { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public EventSource Source { get; init; } = EventSource.Server;
    }
}
