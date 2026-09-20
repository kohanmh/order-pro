using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Countries.Queries.GetCountries;

namespace OrderPro.Modules.Customers.Presentation.Countries;

internal sealed class GetCountries : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCountryApi().MapGet("", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CountryResponse>> result = await sender.Send(new GetCountriesQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }
}