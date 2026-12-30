using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.LookupVendors;

namespace OrderPro.Modules.Pricing.Presentation.Vendors;

internal sealed class LookupVendors : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/admin/vendors/lookup", async (
            Request request,
            ISender sender) =>
        {
            var query = new LookupVendorsQuery(request.Ids);
            Result<IReadOnlyList<VendorLookupResponse>> result = await sender.Send(query);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Pricing);
    }

    internal sealed class Request
    {
        public List<Guid> Ids { get; init; } = [];
    }
}