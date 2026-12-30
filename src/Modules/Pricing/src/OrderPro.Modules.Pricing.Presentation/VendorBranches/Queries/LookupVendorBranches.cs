using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.LookupVendorBranches;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class LookupVendorBranches : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/admin/vendor-branches/lookup", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<VendorBranchLookupResponse>> result =
                await sender.Send(new LookupVendorBranchesQuery(request.Ids), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<IReadOnlyList<VendorBranchLookupResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorBranches);
    }

    internal sealed class Request
    {
        public List<Guid> Ids { get; init; } = [];
    }
}
