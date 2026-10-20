using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.SearchOpportunities;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class SearchAdminOpportunities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/sales-ai/opportunities/search", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SearchOpportunitiesResponse> result = await sender.Send(
                new SearchOpportunitiesQuery(request.Q, request.Limit ?? 20, request.Cursor),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<SearchOpportunitiesResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed record Request(string? Q = null, int? Limit = null, string? Cursor = null);
}
