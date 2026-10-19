using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Commands;
using OrderPro.Modules.MarketingIntel.Domain;
using System.Text.Json.Serialization;
using MediatR;
using Microsoft.Extensions.Options;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Security;

namespace OrderPro.Modules.MarketingIntel.Presentation;

internal sealed class ApplyDeliveryCallback : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("marketing-intel/internal/delivery-callback", async (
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

            Result result = await sender.Send(
                new ApplyDeliveryCallbackCommand(body.ExternalId, body.Status, body.Provider, body.ErrorCode),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public string ExternalId { get; init; } = string.Empty;
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public DeliveryStatus Status { get; init; }
        public string? Provider { get; init; }
        public string? ErrorCode { get; init; }
    }
}
