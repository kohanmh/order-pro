namespace OrderPro.Modules.Inventory.Application.Reservations.Commands.ReserveOrderStock;

internal sealed class ReserveOrderStockCommandValidator : AbstractValidator<ReserveOrderStockCommand>
{
    public ReserveOrderStockCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(x => x.ProductId).NotEmpty();
            item.RuleFor(x => x.OrderItemId).NotEmpty();
            item.RuleFor(x => x.Quantity).GreaterThan(0);
        });
    }
}
