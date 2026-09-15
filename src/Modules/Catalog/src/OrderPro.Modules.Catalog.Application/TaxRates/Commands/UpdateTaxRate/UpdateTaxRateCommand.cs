using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.UpdateTaxRate;

public sealed record UpdateTaxRateCommand(
    Guid Id,
    string Name,
    decimal Percent,
    bool IsDefault,
    bool IsActive,
    string RowVersion,
    string IdempotencyKey) : ICommand;
