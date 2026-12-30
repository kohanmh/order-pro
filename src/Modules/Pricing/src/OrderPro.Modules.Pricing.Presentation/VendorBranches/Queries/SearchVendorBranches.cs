using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.SearchVendorBranches;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class SearchVendorBranches : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/branches/search", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var query = new SearchVendorBranchesQuery(
                request.Q ?? "",
                request.All,
                request.Limit ?? 20,
                request.Cursor,
                userId,
                request.VendorId);
            Result<SearchVendorBranchesResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<SearchVendorBranchesResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorBranches);
    }

    internal sealed record Request(
        Guid? VendorId = null,
        string? Q = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null);
}
