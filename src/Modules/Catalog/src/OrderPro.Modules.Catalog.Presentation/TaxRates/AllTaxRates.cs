using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAllTaxRates;

namespace OrderPro.Modules.Catalog.Presentation.TaxRates;

internal sealed class GetAllTaxRates : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/tax-rates/all", async (
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var query = new GetAllTaxRatesQuery();

            Result<IReadOnlyList<TaxRateResponse>> result =
                await sender.Send(query, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .AllowAnonymous()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Catalog);
    }
}