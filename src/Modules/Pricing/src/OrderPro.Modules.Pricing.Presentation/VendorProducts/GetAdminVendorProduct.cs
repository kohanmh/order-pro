using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProduct;
using OrderPro.Modules.Pricing.Application.VendorProducts.Queries.GetAdminVendorProducts;

namespace OrderPro.Modules.Pricing.Presentation.VendorProducts;

internal sealed class GetAdminVendorProduct : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/vendor-products/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VendorProductAdminResponse> result =
                await sender.Send(new GetAdminVendorProductQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadVendorProducts)
        .Produces<Result<VendorProductAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorProducts);
    }
}
