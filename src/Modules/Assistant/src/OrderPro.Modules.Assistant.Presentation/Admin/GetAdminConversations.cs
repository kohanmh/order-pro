using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Admin;

internal sealed class GetAdminConversations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("assistant/admin/conversations", async (
            int? page,
            int? pageSize,
            Guid? userId,
            Guid? customerId,
            Guid? storeId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedAssistantResult<ListedConversation>> result = await sender.Send(
                new ListConversationsQuery(page ?? 1, pageSize ?? 50, userId, customerId, storeId, status),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ViewAudit)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
