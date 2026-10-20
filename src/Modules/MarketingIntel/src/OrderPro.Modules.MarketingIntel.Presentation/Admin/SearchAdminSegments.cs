using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.SearchAdminSegments;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class SearchAdminSegments : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/segments/search", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<SearchAdminSegmentsResponse> result = await sender.Send(
                new SearchAdminSegmentsQuery(request.Q ?? string.Empty, request.All, request.Limit ?? 20, request.Cursor),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .Produces<Result<SearchAdminSegmentsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed record Request(
        string? Q = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null);
}
