using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchProductIds;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class GetVendorBranchProductIds : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/vendor-branches/{vendorBranchId:guid}/products", async (
            Guid vendorBranchId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<Guid>> result = await sender.Send(
                new GetVendorBranchProductIdsQuery(vendorBranchId),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPricingRead)
        .Produces<Result<IReadOnlyList<Guid>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorBranches);
    }
}
