using System.Security.Claims;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Abstractions.Assistant;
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
                    idempotency,
                    claims.GetPermissions(),
                    VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession visitor)
                        && visitor.CustomerId == body.CustomerId
                        && visitor.StoreId == body.StoreId,
                    VisitorStoreSessionContract.TryRead(claims, out VisitorStoreSession pricingVisitor)
                        ? pricingVisitor.ActorId
                        : claims.GetUserId()),
                cancellationToken);
            return result.Match(
                outcome => Results.Ok(new
                {
                    turnId = outcome.TurnId,
                    conversationId = outcome.ConversationId,
                    status = outcome.Status,
                    businessAction = outcome.BusinessAction,
                    providerTrace = outcome.ProviderTrace,
                    reply = outcome.Reply,
                    replayed = outcome.Replayed,
                    errorCode = outcome.ErrorCode,
                    errorMessage = outcome.ErrorMessage,
                    products = outcome.Products
                }),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerAssistantWrite)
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
