using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrice;
using OrderPro.Modules.Pricing.Application.VendorPrices.Queries.GetAdminVendorPrices;

namespace OrderPro.Modules.Pricing.Presentation.VendorPrices;

internal sealed class GetAdminVendorPrice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("pricing/admin/vendor-prices/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<VendorPriceAdminResponse> result =
                await sender.Send(new GetAdminVendorPriceQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadVendorPrices)
        .Produces<Result<VendorPriceAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorPrices);
    }
}
