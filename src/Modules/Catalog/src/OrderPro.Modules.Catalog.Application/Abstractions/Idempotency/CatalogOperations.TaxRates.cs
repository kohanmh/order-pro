using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Data;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.TaxRates.Commands.ArchiveTaxRate;
using OrderPro.Modules.Catalog.Application.TaxRates.Commands.CreateTaxRate;
using OrderPro.Modules.Catalog.Application.TaxRates.Commands.UpdateTaxRate;

namespace OrderPro.Modules.Catalog.Application.Abstractions.Idempotency;

internal static partial class CatalogOperations
{
    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> ArchiveTaxRate(
        ArchiveTaxRateCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("ArchiveTaxRateCommandHandler", "tax-rates", request.Id));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result<Guid>>> CreateTaxRate(
        CreateTaxRateCommand request, ICatalogMutationActor actor) =>
        Resource(request.IdempotencyKey, actor, Fingerprint("CreateTaxRateCommandHandler",
            request.Name,
            request.Percent,
            request.IsDefault,
            request.IsActive));

    public static Result<IdempotencyExecution<CatalogWriteModule, Result>> UpdateTaxRate(
        UpdateTaxRateCommand request, ICatalogMutationActor actor) =>
        Receipt(request.IdempotencyKey, actor, Fingerprint("UpdateTaxRateCommandHandler",
            request.Id,
            request.Name,
            request.Percent,
            request.IsDefault,
            request.IsActive,
            request.RowVersion));

}
