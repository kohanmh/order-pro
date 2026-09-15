using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.ArchiveTaxRate;

public sealed record ArchiveTaxRateCommand(
    Guid Id,
    string RowVersion,
    string IdempotencyKey) : ICommand;
