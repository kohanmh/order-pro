using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetVendorProductIds;

namespace OrderPro.Modules.Pricing.Presentation.Vendors;

internal sealed class GetVendorProductIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/vendors/{vendorId:guid}/products", async (
            Guid vendorId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result =
                await sender.Send(new GetVendorProductIdsQuery(vendorId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPricingRead)
        .Produces<Result<IReadOnlyList<Guid>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Vendors);
    }
}
