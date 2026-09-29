using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation;

internal sealed class AssistantAdminEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        RouteGroupBuilder admin = app.MapGroup("assistant/admin")
            .RequireAuthorization()
            .HasApiVersion(ApiVersions.V1)
            .WithTags(Tags.Assistant);

        admin.MapGet("conversations", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListConversationsQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem));

        admin.MapPost("conversations/{id:guid}/close", async (Guid id, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new CloseConversationCommand(id), cancellationToken)).Match(() => Results.NoContent(), ApiResults.Problem));

        admin.MapGet("memories", async (ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListMemoriesQuery(), cancellationToken)).Match(Results.Ok, ApiResults.Problem));

        admin.MapPost("memories", async (AdminMemoryBody body, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ProposeMemoryCommand(body.UserId, body.Value ?? string.Empty), cancellationToken))
                .Match(id => Results.Ok(new { id }), ApiResults.Problem));

        admin.MapPut("memories/{id:guid}", async (Guid id, AdminMemoryUpdate body, ISender sender, CancellationToken cancellationToken) =>
        {
            Result result = string.Equals(body.Status, "Rejected", StringComparison.OrdinalIgnoreCase)
                ? await sender.Send(new AdminRejectMemoryCommand(id), cancellationToken)
                : await sender.Send(new AdminConfirmMemoryCommand(id), cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });

        admin.MapGet("turns", async (Guid? conversationId, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListTurnsQuery(conversationId), cancellationToken)).Match(Results.Ok, ApiResults.Problem));

        admin.MapGet("messages", async (Guid? conversationId, ISender sender, CancellationToken cancellationToken) =>
            (await sender.Send(new ListMessagesQuery(conversationId), cancellationToken)).Match(Results.Ok, ApiResults.Problem));
    }

    internal sealed class AdminMemoryBody
    {
        public Guid UserId { get; init; }
        public string? Value { get; init; }
    }

    internal sealed class AdminMemoryUpdate
    {
        public string? Status { get; init; }
    }
}
