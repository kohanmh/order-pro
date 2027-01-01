using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using System.Text.Json.Serialization;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Consents.Commands.RecordConsents;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class RecordConsent : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/consents", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new RecordConsentCommand(
                    body.UserId,
                    body.Destination,
                    body.Channel,
                    body.Decision,
                    body.Purpose,
                    body.CustomerId,
                    body.Source,
                    body.Notes),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid? UserId { get; init; }
        public Guid? CustomerId { get; init; }
        public string? Destination { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public IntelChannel Channel { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ConsentDecision Decision { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ConsentPurpose Purpose { get; init; } = ConsentPurpose.Marketing;
        public string? Source { get; init; }
        public string? Notes { get; init; }
    }
}
