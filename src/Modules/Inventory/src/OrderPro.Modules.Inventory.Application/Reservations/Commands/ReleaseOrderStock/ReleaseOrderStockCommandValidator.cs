namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReleaseOrderStock;

internal sealed class ReleaseOrderStockCommandValidator : AbstractValidator<ReleaseOrderStockCommand>
{
    public ReleaseOrderStockCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.OrderItemIds).NotNull();
    }
}
