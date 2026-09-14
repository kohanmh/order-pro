using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.GrantStoreAccess;

internal sealed class GrantStoreAccessCommandValidator : AbstractValidator<GrantStoreAccessCommand>
{
    public GrantStoreAccessCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.StoreId).NotEmpty();
    }
}
