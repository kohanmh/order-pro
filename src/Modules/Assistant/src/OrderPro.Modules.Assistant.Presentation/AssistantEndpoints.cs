using System.Security.Claims;
using System.Text.Json;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Commands;
using OrderPro.Modules.Assistant.Domain;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation;

internal sealed class AssistantEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("assistant/messages", async (
            SendBody body,
            ClaimsPrincipal claims,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!httpRequest.Headers.TryGetValue("Authorization", out Microsoft.Extensions.Primitives.StringValues header)
                || !header.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Unauthorized();
            }

            string bearer = header.ToString()["Bearer ".Length..].Trim();
            string? idempotency = httpRequest.Headers.TryGetValue(
                "Idempotency-Key",
                out Microsoft.Extensions.Primitives.StringValues idempotencyHeader)
                ? idempotencyHeader.ToString()
                : body.IdempotencyKey;
            Result<AssistantTurnOutcome> result = await sender.Send(
                new SendAssistantMessageCommand(
                    claims.GetUserId(),
                    body.CustomerId,
                    body.StoreId,
                    body.Text,
                    bearer,
                    body.ConversationId,
                    idempotency),
                cancellationToken);
            return result.Match(
                outcome => Results.Ok(new
                {
                    turnId = outcome.TurnId,
                    conversationId = outcome.ConversationId,
                    status = outcome.Status,
                    reply = outcome.Reply,
                    replayed = outcome.Replayed
                }),
                ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);

        app.MapGet("assistant/turns/{id:guid}", async (Guid id, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<TurnStatus> result = await sender.Send(new GetAgentTurnQuery(id, claims.GetUserId()), cancellationToken);
            return result.Match(status => Results.Ok(new { id, status = status.ToString() }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);

        app.MapPost("assistant/reset", async (ResetBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new ResetConversationCommand(claims.GetUserId(), body.CustomerId, body.StoreId),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);

        app.MapPost("assistant/checkout/{cartId:guid}/preview", (Guid cartId, JsonElement body, HttpRequest httpRequest, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            Proxy(cartId, body, httpRequest, claims, sender, confirm: false, cancellationToken))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);

        app.MapPost("assistant/checkout/{cartId:guid}/confirm", (Guid cartId, JsonElement body, HttpRequest httpRequest, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            Proxy(cartId, body, httpRequest, claims, sender, confirm: true, cancellationToken))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);

        app.MapPost("assistant/memory", async (MemoryBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new ProposeMemoryCommand(
                    claims.GetUserId(),
                    body.CustomerId,
                    body.StoreId,
                    body.Category,
                    body.Content),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id, status = MemoryStatus.Proposed.ToString() }), ApiResults.Problem);
        }).RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);

        app.MapPost("assistant/memory/{id:guid}/confirm", async (Guid id, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ConfirmMemoryCommand(id, claims.GetUserId()), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);

        app.MapPut("assistant/memory/{id:guid}", async (Guid id, MemoryUpdateBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new UpdateMemoryCommand(id, claims.GetUserId(), body.Content), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);

        app.MapDelete("assistant/memory/{id:guid}", async (Guid id, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new DeleteMemoryCommand(id, claims.GetUserId()), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization().HasApiVersion(ApiVersions.V1).WithTags(Tags.Assistant);
    }

    private static async Task<IResult> Proxy(
        Guid cartId,
        JsonElement body,
        HttpRequest httpRequest,
        ClaimsPrincipal claims,
        ISender sender,
        bool confirm,
        CancellationToken cancellationToken)
    {
        if (!httpRequest.Headers.TryGetValue("Authorization", out Microsoft.Extensions.Primitives.StringValues header)
            || !header.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return Results.Unauthorized();
        }

        string bearer = header.ToString()["Bearer ".Length..].Trim();
        Result<string> result = await sender.Send(
            new CheckoutProxyCommand(cartId, claims.GetUserId(), bearer, body.GetRawText(), confirm),
            cancellationToken);
        return result.IsFailure ? ApiResults.Problem(Result.Failure(result.Error)) : Results.Content(result.Value, "application/json");
    }

    internal sealed class SendBody
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string Text { get; init; } = string.Empty;
        public Guid? ConversationId { get; init; }
        public string? IdempotencyKey { get; init; }
    }

    internal sealed class ResetBody
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
    }

    internal sealed class MemoryBody
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string Category { get; init; } = "PreferredBrand";
        public string Content { get; init; } = string.Empty;
    }

    internal sealed class MemoryUpdateBody
    {
        public string Content { get; init; } = string.Empty;
    }
}
