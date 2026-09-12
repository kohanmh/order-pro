using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;

namespace OrderPro.Modules.Customers.Presentation.Provinces;

internal sealed class GetProvinces : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("provinces", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ProvinceResponse>> result = await sender.Send(new GetProvincesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Provinces);
    }
}