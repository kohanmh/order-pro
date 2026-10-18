using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Assistant.Application.Commands;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Admin;

internal sealed class GetAdminTurns : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("assistant/admin/turns", async (
            int? page,
            int? pageSize,
            Guid? conversationId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedAssistantResult<ListedTurn>> result = await sender.Send(
                new ListTurnsQuery(page ?? 1, pageSize ?? 50, conversationId, status),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ViewAudit)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
