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
            string? query,
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<SearchVendorResponse>> result =
                await sender.Send(new SearchVendorsQuery(query ?? string.Empty, limit ?? 20), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .WithName("SearchVendors")
        .RequireAuthorization()
        .Produces<Result<IReadOnlyList<SearchVendorResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Vendors);
    }
}
