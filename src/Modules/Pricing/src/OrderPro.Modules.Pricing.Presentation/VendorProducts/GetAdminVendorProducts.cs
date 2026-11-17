using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

namespace OrderPro.Modules.Pricing.Presentation.VendorProducts;

internal sealed class GetAdminVendorProducts : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/vendor-products", async (
            int page,
            int pageSize,
            string? searchTerm,
            Guid? vendorId,
            Guid? branchId,
            bool? isActive,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminVendorProductsQuery(
                Page: page,
                PageSize: pageSize,
                searchTerm ?? string.Empty,
                vendorId,
                branchId,
                isActive);
            Result<PaginatedResult<VendorProductAdminItemResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadVendorProducts)
        .Produces<Result<PaginatedResult<VendorProductAdminItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorProducts);
    }
}
