using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranch;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendorBranches;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class GetAdminVendorBranch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/branches/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VendorBranchAdminResponse> result =
                await sender.Send(new GetAdminVendorBranchQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadVendorBranches)
        .Produces<Result<VendorBranchAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorBranches);
    }
}
