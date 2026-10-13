using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;
using Microsoft.AspNetCore.Http;

namespace OrderPro.Modules.Assistant.Presentation.Mobile;

internal sealed class MobileAssistantEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("mobile/assistant/conversations", async (
            ConversationBody body,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MobileConversationResponse> result = await sender.Send(
                new OpenMobileConversationCommand(
                    claims.GetUserId(),
                    body.CustomerId,
                    body.StoreId,
                    Bearer(httpContext)),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);

        app.MapGet("mobile/assistant/conversations/{id:guid}/messages", async (
            Guid id,
            Guid customerId,
            Guid storeId,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MobileHistoryResponse> result = await sender.Send(
                new GetMobileHistoryQuery(claims.GetUserId(), id, customerId, storeId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);

        app.MapPost("mobile/assistant/turns", async (
            TurnBody body,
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
                    Bearer(httpContext),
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

        app.MapGet("mobile/assistant/turns/{id:guid}", async (
            Guid id,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<MobileTurnStatusResponse> result = await sender.Send(
                new GetMobileTurnStatusQuery(claims.GetUserId(), id),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);

        app.MapPost("mobile/assistant/conversations/{id:guid}/reset", async (
            Guid id,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ResetMobileConversationCommand(claims.GetUserId(), id),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    private static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }

    internal sealed class ConversationBody
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
    }

    internal sealed class TurnBody
    {
        public Guid ConversationId { get; init; }
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string Message { get; init; } = string.Empty;
        public string? IdempotencyKey { get; init; }
    }
}
