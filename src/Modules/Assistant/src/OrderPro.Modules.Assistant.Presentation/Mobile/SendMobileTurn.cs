using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class SendMobileTurn : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/assistant/turns", async (
            Request body,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string? idempotency = httpContext.Request.Headers.TryGetValue(
                "Idempotency-Key",
                out Microsoft.Extensions.Primitives.StringValues header)
                ? header.ToString()
                : body.IdempotencyKey;
            Result<MobileTurnResponse> result = await sender.Send(
                new SendMobileTurnCommand(
                    claims.GetUserId(),
                    body.ConversationId,
                    body.CustomerId,
                    body.StoreId,
                    MobileAssistantHttp.Bearer(httpContext),
                    body.Message,
                    idempotency),
                cancellationToken);
            if (result.IsFailure && result.Error.Code.Contains("RateLimited", StringComparison.Ordinal))
            {
                return Results.Json(
                    new { title = result.Error.Description, code = result.Error.Code },
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    internal sealed class Request
    {
        public Guid ConversationId { get; init; }
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string Message { get; init; } = string.Empty;
        public string? IdempotencyKey { get; init; }
    }
}
