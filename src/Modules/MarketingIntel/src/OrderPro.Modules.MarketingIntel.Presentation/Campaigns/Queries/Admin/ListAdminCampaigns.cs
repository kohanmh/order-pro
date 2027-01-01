using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class ListAdminCampaigns : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/automation/campaigns", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<ListedCampaign>> result = await sender.Send(
                new ListCampaignsQuery(request.Page, request.PageSize ?? 10, request.SearchTerm ?? ""),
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
