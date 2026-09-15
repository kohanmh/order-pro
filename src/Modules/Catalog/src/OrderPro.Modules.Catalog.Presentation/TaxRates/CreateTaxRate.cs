using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.TaxRates.Commands.CreateTaxRate;

namespace OrderPro.Modules.Catalog.Presentation.TaxRates;

internal sealed class CreateTaxRate : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/tax-rates", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateTaxRateCommand(
                Name: request.Name,
                Percent: request.Percent,
                IsDefault: request.IsDefault,
                IsActive: request.IsActive,
                IdempotencyKey: request.IdempotencyKey);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/catalog/admin/tax-rates/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.TaxRates);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public decimal Percent { get; init; }
        public bool IsDefault { get; init; }
        public bool IsActive { get; init; } = true;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
