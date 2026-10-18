using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation;

internal sealed class SendAssistantMessage : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("assistant/messages", async (
            Request body,
            ClaimsPrincipal claims,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            string bearer = AssistantHttp.Bearer(httpContext);
            if (string.IsNullOrWhiteSpace(bearer))
            {
                return Results.Unauthorized();
            }

            string? idempotency = httpContext.Request.Headers.TryGetValue(
                "Idempotency-Key",
                out Microsoft.Extensions.Primitives.StringValues header)
                ? header.ToString()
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
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string Text { get; init; } = string.Empty;
        public Guid? ConversationId { get; init; }
        public string? IdempotencyKey { get; init; }
    }
}
