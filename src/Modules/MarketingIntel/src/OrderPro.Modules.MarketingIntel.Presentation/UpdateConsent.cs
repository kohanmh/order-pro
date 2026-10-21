using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Consents.Commands.Update;
using OrderPro.Modules.MarketingIntel.Domain;
using System.Text.Json.Serialization;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class UpdateConsent : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("marketing-intel/consents/{id:guid}", async (
            Guid id,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateConsentCommand(
                    id,
                    body.UserId,
                    body.CustomerId,
                    body.Destination,
                    body.Channel,
                    body.Decision,
                    body.Purpose,
                    body.Source,
                    body.Notes),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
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
