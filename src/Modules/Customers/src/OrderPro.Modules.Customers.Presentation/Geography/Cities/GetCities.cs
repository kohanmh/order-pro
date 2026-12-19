using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities;

namespace OrderPro.Modules.Customers.Presentation.Geography.Cities;

internal sealed class GetCities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCityApi().MapGet("", async (
            int page,
            int pageSize,
            int? countryId,
            int? provinceId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<CityResponse>> result = await sender.Send(
                new GetCitiesQuery(page, pageSize, countryId, provinceId, searchTerm ?? ""),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<CityResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
