using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Catalog.Application.TaxRates.Commands.CreateTaxRate;

public sealed record CreateTaxRateCommand(
    string Name,
    decimal Percent,
    bool IsDefault,
    bool IsActive,
    string IdempotencyKey) : ICommand<Guid>;
