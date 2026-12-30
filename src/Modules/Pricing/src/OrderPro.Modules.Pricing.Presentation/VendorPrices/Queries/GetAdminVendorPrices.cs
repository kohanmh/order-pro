using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

namespace OrderPro.Modules.Pricing.Presentation.VendorPrices;

internal sealed class GetAdminVendorPrices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/vendor-prices", async (
            int page,
            int pageSize,
            string? searchTerm,
            Guid? vendorId,
            Guid? branchId,
            Guid? vendorProductId,
            Guid? customerId,
            Guid? storeId,
            bool? isActive,
            DateTime? validFromUtc,
            DateTime? validToUtc,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAdminVendorPricesQuery(
                Page: page,
                PageSize: pageSize,
                searchTerm ?? string.Empty,
                vendorId,
                branchId,
                vendorProductId,
                customerId,
                storeId,
                isActive,
                validFromUtc,
                validToUtc);
            Result<PaginatedResult<VendorPriceAdminResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadVendorPrices)
        .Produces<Result<PaginatedResult<VendorPriceAdminResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorPrices);
    }
}
