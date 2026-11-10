using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.SearchVendors;

namespace OrderPro.Modules.Pricing.Presentation.Vendors;

internal sealed class SearchVendors : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/vendors/search", async (
            [AsParameters] Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var query = new SearchVendorsQuery(
                request.Q ?? "",
                request.All,
                request.Limit ?? 20,
                request.Cursor,
                userId);
            Result<SearchVendorsResponse> result = await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerPricingRead)
        .Produces<Result<SearchVendorsResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Vendors);
    }

    internal sealed record Request(
        string? Q = null,
        bool All = false,
        int? Limit = null,
        string? Cursor = null);
}
