using OrderPro.BuildingBlocks.Presentation.Results;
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
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<ListedTurn>> result = await sender.Send(
                new ListTurnsQuery(
                    page ?? 1,
                    pageSize ?? 50,
                    conversationId,
                    status,
                    searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ViewAudit)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
