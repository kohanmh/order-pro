using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Ordering.Application.VendorOrders.Queries.GetVendorOrder;

namespace OrderPro.Modules.Ordering.Presentation.VendorOrders;

internal sealed class GetVendorOrder : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/vendor-orders/{id:guid}", async (
            Guid id,
            HttpContext httpContext,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VendorOrderDetailResponse> result =
                await sender.Send(new GetVendorOrderQuery(id, Bearer(httpContext)), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.GetOrders)
        .Produces<Result<VendorOrderDetailResponse>>(StatusCodes.Status200OK, "application/json")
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
