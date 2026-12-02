using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.VendorBranchAccessRequests.Queries.GetVendorBranchAccessRequests;

namespace OrderPro.Modules.Customers.Presentation.VendorBranchAccessRequests;

internal sealed class GetVendorBranchAccessRequest : IEndpoint
{
    internal const string Route = "customers/admin/vendor-branch-access-requests";

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(Route, async (
            [AsParameters] VendorBranchAccessRequestFilters filters,
            ISender sender,
            CancellationToken cancellationToken,
            int page = 1,
            int pageSize = 10) =>
        {
            Result<PaginatedResult<VendorBranchAccessRequestItem>> result = await sender.Send(
                new GetVendorBranchAccessRequestsQuery(
                    page, pageSize, filters.Status, filters.TagCode, filters.VendorCode, filters.StoreName),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
