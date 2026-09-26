using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.RemoveCustomerCategory;

internal sealed class RemoveCustomerCategoryCommandValidator : AbstractValidator<RemoveCustomerCategoryCommand>
{
    public RemoveCustomerCategoryCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.CategoryId).NotEmpty();
    }
}
