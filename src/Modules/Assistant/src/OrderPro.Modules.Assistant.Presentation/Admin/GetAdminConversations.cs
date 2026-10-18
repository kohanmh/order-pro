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
            string? status,
            HttpRequest httpRequest,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!httpRequest.Headers.TryGetValue("Authorization", out Microsoft.Extensions.Primitives.StringValues header)
                || !header.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return Results.Unauthorized();
            }

            string bearer = header.ToString()["Bearer ".Length..].Trim();
            Result<PaginatedAssistantResult<ListedConversation>> result = await sender.Send(
                new ListConversationsQuery(page ?? 1, pageSize ?? 50, status, bearer),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ViewAudit)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Assistant);
    }
}
