using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.CreateCustomer;


internal sealed class CreateCustomerCommandValidator : AbstractValidator<CreateCustomerCommand>
{
    public CreateCustomerCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty();
    }
}