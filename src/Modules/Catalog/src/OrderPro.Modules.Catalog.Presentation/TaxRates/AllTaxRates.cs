using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;

namespace OrderPro.Modules.Catalog.Presentation.TaxRates;

internal sealed class GetAllTaxRates : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/tax-rates/all", async (
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAllTaxRatesQuery(searchTerm ?? "");

            Result<IReadOnlyList<TaxRateResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Catalog);
    }
}