using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RestoreCustomer;

internal sealed class RestoreCustomerCommandValidator : AbstractValidator<RestoreCustomerCommand>
{
    public RestoreCustomerCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
