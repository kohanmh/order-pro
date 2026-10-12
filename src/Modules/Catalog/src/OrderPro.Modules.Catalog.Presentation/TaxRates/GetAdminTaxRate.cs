using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRate;
using OrderPro.Modules.Catalog.Application.TaxRates.Queries.GetAdminTaxRates;

namespace OrderPro.Modules.Catalog.Presentation.TaxRates;

internal sealed class GetAdminTaxRate : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("catalog/admin/tax-rates/{id:guid}", async (
            Guid id,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<TaxRateAdminResponse> result = await sender.Send(new GetAdminTaxRateQuery(id), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReadTaxRates)
        .Produces<Result<TaxRateAdminResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.TaxRates);
    }
}
