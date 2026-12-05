using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

namespace OrderPro.Modules.Ordering.Presentation.VendorOrders;

internal sealed class GetVendorOrders : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/vendor-orders/", async (
            int? page,
            int? pageSize,
            Guid? orderId,
            Guid? vendorBranchId,
            string? status,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetVendorOrdersQuery(
                page ?? 1,
                pageSize ?? 25,
                orderId,
                vendorBranchId,
                status,
                Bearer(httpContext));
            Result<PaginatedResult<VendorOrderListItemResponse>> result =
                await sender.Send(query, cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<PaginatedResult<VendorOrderListItemResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorOrders);
    }

    private static string Bearer(HttpContext httpContext)
    {
        string raw = httpContext.Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        return raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? raw[prefix.Length..].Trim()
            : raw.Trim();
    }
}
