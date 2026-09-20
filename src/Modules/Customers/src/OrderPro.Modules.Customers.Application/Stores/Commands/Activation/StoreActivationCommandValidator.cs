using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Stores.Commands.Activation;

internal sealed class StoreActivationCommandValidator : AbstractValidator<StoreActivationCommand>
{
    public StoreActivationCommandValidator()
    {
        RuleFor(x => x.StoreId)
            .NotEmpty();
    }
}