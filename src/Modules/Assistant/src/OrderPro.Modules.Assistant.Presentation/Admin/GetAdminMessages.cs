using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Admin;

internal sealed class GetAdminMessages : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("assistant/admin/messages", async (
            int? page,
            int? pageSize,
            Guid? conversationId,
            string? role,
            string? toolName,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedAssistantResult<ListedMessage>> result = await sender.Send(
                new ListMessagesQuery(page ?? 1, pageSize ?? 50, conversationId, role, toolName),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ViewAudit)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
