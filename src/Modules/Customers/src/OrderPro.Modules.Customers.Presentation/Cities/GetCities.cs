using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.Modules.Customers.Application.Cities.Queries.GetCities;

namespace OrderPro.Modules.Customers.Presentation.Cities;

internal sealed class GetCities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCityApi().MapGet("", async (ISender sender, ICacheService cacheService, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CityResponse>> result = await sender.Send(new GetCitiesQuery(CountryId: 1), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<CityResponse>>(StatusCodes.Status200OK, "application/json");
    }
}
