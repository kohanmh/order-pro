using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendor;
using OrderPro.Modules.Pricing.Application.Vendors.Queries.GetAdminVendors;

namespace OrderPro.Modules.Pricing.Presentation.Vendors;

internal sealed class GetAdminVendor : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/vendors/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VendorAdminResponse> result =
                await sender.Send(new GetAdminVendorQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadVendors)
        .Produces<Result<VendorAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Vendors);
    }
}
