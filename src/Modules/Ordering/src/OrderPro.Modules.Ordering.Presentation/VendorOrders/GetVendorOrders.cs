using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.VendorOrders;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrders;

namespace OrderPro.Modules.Ordering.Presentation.VendorOrders;

internal sealed class GetVendorOrders : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/vendor-orders/", async (
            Guid? orderId,
            Guid? vendorBranchId,
            string? status,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<VendorOrderResponse>> result =
                await sender.Send(new GetVendorOrdersQuery(orderId, vendorBranchId, status), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<VendorOrderResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorOrders);
    }
}
