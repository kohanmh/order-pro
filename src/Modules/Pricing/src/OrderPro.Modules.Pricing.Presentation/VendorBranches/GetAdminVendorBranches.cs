using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class GetAdminVendorBranches : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/branches", async (
            int page,
            int pageSize,
            string? searchTerm,
            Guid? vendorId,
            bool? isActive,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminVendorBranchesQuery(
                Page: page,
                PageSize: pageSize,
                searchTerm ?? string.Empty,
                vendorId,
                isActive);
            Result<PaginatedResult<VendorBranchAdminListItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadVendorBranches)
        .Produces<Result<PaginatedResult<VendorBranchAdminListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorBranches);
    }
}
