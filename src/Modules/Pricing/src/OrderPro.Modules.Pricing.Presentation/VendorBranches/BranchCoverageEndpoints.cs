using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.SaveBranchCoverage;
using OrderPro.Modules.Pricing.Application.VendorBranches.Queries.GetBranchCoverage;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class BranchCoverageEndpoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        const string path = "pricing/admin/branches/{id:guid}/coverage";
        app.MapGet(path, async (Guid id, string? searchTerm, ISender sender, CancellationToken ct) =>
        {
            Result<IReadOnlyList<BranchCoverageResponse>> result = await sender.Send(
                new GetBranchCoverageQuery(id, searchTerm ?? string.Empty),
                ct);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.ReadVendorBranches).HasApiVersion(ApiVersions.V1).WithTags(Tags.VendorBranches);

        app.MapPut(path, async (Guid id, Request request, ClaimsPrincipal claims, ISender sender, CancellationToken ct) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actor))
            {
                return Results.Unauthorized();
            }
            Result result = await sender.Send(new SaveBranchCoverageCommand(id, actor, request.Vertices, request.Publish), ct);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        }).RequireAuthorization(Permissions.UpdateVendorBranches).HasApiVersion(ApiVersions.V1).WithTags(Tags.VendorBranches);
    }

    internal sealed record Request(IReadOnlyList<CoverageVertex> Vertices, bool Publish);
}
