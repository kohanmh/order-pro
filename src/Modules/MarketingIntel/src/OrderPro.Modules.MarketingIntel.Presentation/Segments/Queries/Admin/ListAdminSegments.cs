using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.MarketingIntel.Application.Segments.Queries.GetAdminSegments;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class ListAdminSegments : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/segments", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<AdminSegmentItemResponse>> result = await sender.Send(
                new GetAdminSegmentsQuery(request.Page, request.PageSize ?? 10, request.SearchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.View)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }

    internal sealed class Request
    {
        public int Page { get; init; } = 1;
        public int? PageSize { get; init; } = 10;
        public string? SearchTerm { get; init; }
    }
}
