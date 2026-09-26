using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAllVendorBranches;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class GetAllVendorBranches : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/branches/all", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<VendorBranchLookupResponse>> result =
                await sender.Send(new GetAllVendorBranchesQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("GetAllVendorBranches")
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<VendorBranchLookupResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorBranches);
    }
}
