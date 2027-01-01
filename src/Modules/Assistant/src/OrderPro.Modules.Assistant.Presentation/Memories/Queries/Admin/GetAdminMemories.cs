using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.Assistant.Presentation.Admin;

internal sealed class GetAdminMemories : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("assistant/admin/memories", async (
            int? page,
            int? pageSize,
            Guid? customerId,
            Guid? storeId,
            string? status,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<ListedMemory>> result = await sender.Send(
                new ListMemoriesQuery(
                    page ?? 1,
                    pageSize ?? 50,
                    customerId,
                    storeId,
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
