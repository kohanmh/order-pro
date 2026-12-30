using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;

namespace OrderPro.Modules.Pricing.Presentation.Vendors;

internal sealed class GetAdminVendors : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/vendors", async (
            int page,
            int pageSize,
            string? searchTerm,
            bool? isActive,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminVendorsQuery(
                Page: page,
                PageSize: pageSize,
                searchTerm ?? string.Empty,
                isActive);
            Result<PaginatedResult<VendorAdminListItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadVendors)
        .Produces<Result<PaginatedResult<VendorAdminListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Vendors);
    }
}
