using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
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
                    idempotency,
                    body.Lines,
                    claims.GetPermissions(),
                    VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession visitor)
                        && visitor.CustomerId == body.CustomerId
                        && visitor.StoreId == body.StoreId,
                    VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession pricingVisitor)
                        ? pricingVisitor.ActorId
                        : claims.GetUserId()),
                cancellationToken);
            if (result.IsFailure && result.Error.Code.Contains("RateLimited", StringComparison.Ordinal))
            {
                return Results.Json(
                    new { title = result.Error.Description, code = result.Error.Code },
                    statusCode: StatusCodes.Status429TooManyRequests);
            }

            if (result.IsFailure && IsProviderFailure(result.Error.Code))
            {
                return Results.Json(
                    new
                    {
                        title = result.Error.Code,
                        detail = result.Error.Description,
                        status = StatusCodes.Status503ServiceUnavailable
                    },
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerAssistantWrite)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    private static bool IsProviderFailure(string code) =>
        code.Contains("Provider", StringComparison.OrdinalIgnoreCase)
        || string.Equals(code, "provider_error", StringComparison.OrdinalIgnoreCase)
        || string.Equals(code, "provider_timeout", StringComparison.OrdinalIgnoreCase);

    internal sealed class Request
    {
        public Guid ConversationId { get; init; }
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string Message { get; init; } = string.Empty;
        public string? IdempotencyKey { get; init; }
        public IReadOnlyList<AssistantCartLine>? Lines { get; init; }
    }
}
