using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Customers.Application.Cities.Queries.GetCities;

namespace OrderPro.Modules.Customers.Presentation.Cities;

internal sealed class GetCities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("cities", async (ISender sender, ICacheService cacheService, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CityResponse>> result = await sender.Send(new GetCitiesQuery(CountryId: 1), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Cities);
    }
}
