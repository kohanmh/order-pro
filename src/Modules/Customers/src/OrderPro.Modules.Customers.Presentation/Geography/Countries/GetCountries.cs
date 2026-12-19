using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Countries.Queries.GetCountries;

namespace OrderPro.Modules.Customers.Presentation.Geography.Countries;

internal sealed class GetCountries : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCountryApi().MapGet("", async (
            int page,
            int pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<CountryResponse>> result = await sender.Send(
                new GetCountriesQuery(page, pageSize, searchTerm ?? ""),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<CountryResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
