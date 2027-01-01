using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Admin;

internal sealed class GetAdminConversations : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("assistant/admin/conversations", async (
            int? page,
            int? pageSize,
            string? status,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<ListedConversation>> result = await sender.Send(
                new ListConversationsQuery(page ?? 1, pageSize ?? 50, status, searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ViewAudit)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
