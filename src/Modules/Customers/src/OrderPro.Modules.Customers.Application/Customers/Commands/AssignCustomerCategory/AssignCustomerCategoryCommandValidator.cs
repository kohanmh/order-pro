using FluentValidation;

namespace OrderPro.Modules.Customers.Application.Customers.Commands.AssignCustomerCategory;

internal sealed class AssignCustomerCategoryCommandValidator : AbstractValidator<AssignCustomerCategoryCommand>
{
    public AssignCustomerCategoryCommandValidator()
    {
        RuleFor(x => x.CustomerId).NotEmpty();
        RuleFor(x => x.CategoryIds).NotNull().NotEmpty();
        RuleForEach(x => x.CategoryIds).NotEmpty();
    }
}
