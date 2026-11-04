using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Domain;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.Extensions.Options;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;
using OrderPro.Modules.MarketingIntel.Application.KillSwitches.Queries.EvaluateSendGate;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class EvaluateSendGate : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/internal/send-gate", async (
            Request body,
            HttpContext httpContext,
            IOptions<MarketingIntelOptions> options,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!InternalKey.Matches(httpContext, options.Value.InternalApiKey))
            {
                return Results.Unauthorized();
            }

            Result<SendGate> result = await sender.Send(
                new EvaluateSendGateQuery(body.UserId, body.Destination, body.Channel),
                cancellationToken);
            return result.Match(
                gate => Results.Ok(new { allowed = gate.Allowed, reason = gate.Reason }),
                ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public Guid? UserId { get; init; }
        public string? Destination { get; init; }
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public IntelChannel Channel { get; init; }
    }
}
