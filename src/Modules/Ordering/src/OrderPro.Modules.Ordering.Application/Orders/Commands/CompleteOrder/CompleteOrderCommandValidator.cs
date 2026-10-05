using FluentValidation;

namespace OrderPro.Modules.Ordering.Application.Orders.Commands.CompleteOrder;

internal sealed class CompleteOrderCommandValidator : AbstractValidator<CompleteOrderCommand>
{
    public CompleteOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).NotEmpty();
    }
}
