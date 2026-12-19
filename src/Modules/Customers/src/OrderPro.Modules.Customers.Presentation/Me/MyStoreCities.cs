using MediatR;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed class MyStoreCities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("me/stores/cities", async (string? search, ISender sender, CancellationToken ct) =>
        {
            Result<PaginatedResult<CityResponse>> result = await sender.Send(
                new GetCitiesQuery(1, 25, null, null, search?.Trim() ?? string.Empty), ct);
            return result.Match(Results.Ok, ApiResults.Problem);
        }).RequireAuthorization(Permissions.CustomerProfileRead).HasApiVersion(ApiVersions.V1).WithTags(Tags.Me);
    }
}
