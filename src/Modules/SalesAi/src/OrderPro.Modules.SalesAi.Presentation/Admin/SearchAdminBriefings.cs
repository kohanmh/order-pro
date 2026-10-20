using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.SearchBriefings;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class SearchAdminBriefings : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/sales-ai/briefings/search", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SearchBriefingsResponse> result = await sender.Send(
                new SearchBriefingsQuery(request.Q, request.Limit ?? 20, request.Cursor),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<SearchBriefingsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed record Request(string? Q = null, int? Limit = null, string? Cursor = null);
}
