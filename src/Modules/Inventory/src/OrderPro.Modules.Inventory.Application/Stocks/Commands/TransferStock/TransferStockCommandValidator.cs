using OrderPro.BuildingBlocks.Application.Validation;

namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.TransferStock;

internal sealed class TransferStockCommandValidator : AbstractValidator<TransferStockCommand>
{
    public TransferStockCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.SourceWarehouseId).NotEmpty();
        RuleFor(x => x.DestinationWarehouseId).NotEmpty();
        RuleFor(x => x.Quantity).GreaterThan(0);
        RuleFor(x => x.IdempotencyKey).ValidIdempotencyKey();
        RuleFor(x => x.CorrelationId).NotEmpty();
    }
}
