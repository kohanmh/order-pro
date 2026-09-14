using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantCustomerMembership;

internal sealed class GrantCustomerMembershipCommandValidator : AbstractValidator<GrantCustomerMembershipCommand>
{
    public GrantCustomerMembershipCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
    }
}
