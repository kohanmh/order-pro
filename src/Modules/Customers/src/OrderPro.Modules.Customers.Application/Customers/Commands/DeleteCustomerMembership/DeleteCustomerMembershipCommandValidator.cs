using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.DeleteCustomerMembership;

internal sealed class DeleteCustomerMembershipCommandValidator : AbstractValidator<DeleteCustomerMembershipCommand>
{
    public DeleteCustomerMembershipCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
