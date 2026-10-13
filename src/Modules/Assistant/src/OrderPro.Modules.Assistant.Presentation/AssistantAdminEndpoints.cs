using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation;

internal sealed class AssistantAdminEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        RouteGroupBuilder admin = app.MapGroup("assistant/admin")
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Assistant);

        admin.MapGet("conversations", async (
            int? page,
            int? pageSize,
            Guid? userId,
            Guid? customerId,
            Guid? storeId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
            (await sender.Send(
                new ListConversationsQuery(page ?? 1, pageSize ?? 50, userId, customerId, storeId, status),
                cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.ViewAudit);

        admin.MapPost("conversations/{id:guid}/close", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CloseConversationCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem))
            .RequireAuthorization(Permissions.CloseConversation);

        admin.MapGet("memories", async (
            int? page,
            int? pageSize,
            Guid? customerId,
            Guid? storeId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
            (await sender.Send(
                new ListMemoriesQuery(page ?? 1, pageSize ?? 50, customerId, storeId, status),
                cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.ViewAudit);

        admin.MapPost("memories", async (AdminMemoryBody body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(
                new ProposeMemoryCommand(
                    body.UserId == Guid.Empty ? claims.GetUserId() : body.UserId,
                    body.CustomerId,
                    body.StoreId,
                    body.Category ?? "PreferredBrand",
                    body.Value ?? string.Empty),
                cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem))
            .RequireAuthorization(Permissions.ManageMemory);

        admin.MapPut("memories/{id:guid}", async (Guid id, AdminMemoryUpdate body, ClaimsPrincipal claims, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = string.Equals(body.Status, "Rejected", StringComparison.OrdinalIgnoreCase)
                ? await sender.Send(new AdminRejectMemoryCommand(id, claims.GetUserId()), cancellationToken)
                : await sender.Send(new AdminConfirmMemoryCommand(id, claims.GetUserId()), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization(Permissions.ManageMemory);

        admin.MapGet("turns", async (
            int? page,
            int? pageSize,
            Guid? conversationId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
            (await sender.Send(
                new ListTurnsQuery(page ?? 1, pageSize ?? 50, conversationId, status),
                cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.ViewAudit);

        admin.MapGet("messages", async (
            int? page,
            int? pageSize,
            Guid? conversationId,
            string? role,
            string? toolName,
            ISender sender,
            CancellationToken cancellationToken) =>
            (await sender.Send(
                new ListMessagesQuery(page ?? 1, pageSize ?? 50, conversationId, role, toolName),
                cancellationToken)).Match(Results.Ok, ApiResults.Problem))
            .RequireAuthorization(Permissions.ViewAudit);
    }

    internal sealed class AdminMemoryBody
    {
        public Guid UserId { get; init; }
        public Guid CustomerId { get; init; }
        public Guid StoreId { get; init; }
        public string? Category { get; init; }
        public string? Value { get; init; }
    }

    internal sealed class AdminMemoryUpdate
    {
        public string? Status { get; init; }
    }
}
