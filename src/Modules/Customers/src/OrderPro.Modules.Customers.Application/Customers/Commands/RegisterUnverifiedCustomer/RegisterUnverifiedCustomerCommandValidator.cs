using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RegisterUnverifiedCustomer;

internal sealed class RegisterUnverifiedCustomerCommandValidator : AbstractValidator<RegisterUnverifiedCustomerCommand>
{
    public RegisterUnverifiedCustomerCommandValidator()
    {
        RuleFor(command => command.EventId).NotEmpty();
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.FirstName).NotEmpty().MaximumLength(150);
        RuleFor(command => command.LastName).MaximumLength(150);
    }
}
