using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetVendorBranchMethodRestrictions;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class GetVendorBranchMethodRestrictions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/vendor-branches/{id:guid}/method-restrictions", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VendorBranchMethodRestrictionsResponse> result =
                await sender.Send(new GetVendorBranchMethodRestrictionsQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPricingRead)
        .Produces<VendorBranchMethodRestrictionsResponse>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorBranches);
    }
}
