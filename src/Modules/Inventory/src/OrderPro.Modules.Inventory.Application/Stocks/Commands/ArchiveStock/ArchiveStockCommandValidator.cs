namespace OrderPro.Modules.Inventory.Application.Stocks.Commands.ArchiveStock;

internal sealed class ArchiveStockCommandValidator : AbstractValidator<ArchiveStockCommand>
{
    public ArchiveStockCommandValidator()
    {
        RuleFor(x => x.StockId).NotEmpty();
    }
}
